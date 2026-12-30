using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using PrepperApiModels;
namespace Prepper;
internal interface IDeviceSessionStorage
{
    Task<string?> ReadAsync();
    Task WriteAsync(string value);
    void Clear();
}
internal sealed record DeviceConnection(string Id, string Server, DeviceSessionTokens Tokens, DateTimeOffset ExpiresAt,
    LocalAccountSummary? Account = null, string? HouseholdId = null, bool MembershipKnown = false, bool ResourcesReviewed = false, string? HouseholdName = null, bool MapsReviewed = false);
internal sealed record DeviceConnections(string? ActiveId, DeviceConnection[] Sessions);
internal sealed class AppConnection(IDeviceSessionStorage storage, HttpClient http, Func<HttpMessageHandler>? requestHandlerFactory = null)
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private DeviceConnections saved = new(null, []);
    public bool Initialized { get; private set; }
    public bool Resetting { get; private set; }
    public bool ShowJoin { get; private set; }
    public InvitationLink? PendingInvite { get; private set; }
    public string? Message { get; private set; }
    public DeviceConnection? Active => saved.Sessions.FirstOrDefault(value => value.Id == saved.ActiveId);
    public IReadOnlyList<DeviceConnection> Sessions => saved.Sessions;
    public event Action? Changed;
    public long Revision { get; private set; }
    private void NotifyChanged() { Revision++; Changed?.Invoke(); }
    public async Task InitializeAsync()
    {
        await gate.WaitAsync();
        try
        {
            if (Initialized) return;
            try { var json = await storage.ReadAsync(); saved = json is null ? new(null, []) : JsonSerializer.Deserialize<DeviceConnections>(json) ?? new(null, []); }
            catch (Exception exception) when (exception is JsonException or IOException or InvalidOperationException or System.Security.Cryptography.CryptographicException)
            { Message = "Saved app access could not be opened. Reset this app in Settings or join again."; }
            Initialized = true;
        }
        finally { gate.Release(); }
        NotifyChanged();
    }
    public void OpenInvitation(string link)
    {
        if (!InvitationLink.TryParse(link, out var invitation)) { PendingInvite = null; Message = "This is not a valid YourPrepared invitation link."; ShowJoin = true; }
        else { PendingInvite = invitation; ShowJoin = true; Message = null; }
        NotifyChanged();
    }
    public void BeginJoin() { ShowJoin = true; PendingInvite = null; Message = null; NotifyChanged(); }
    public void CancelJoin() { ShowJoin = false; PendingInvite = null; Message = null; NotifyChanged(); }
    public async Task<InvitationPreview> PreviewAsync()
    {
        var invite = PendingInvite ?? throw new InvalidOperationException("Scan or paste an invitation first.");
        using var response = await http.PostAsJsonAsync(new Uri(invite.Server, "api/invitations/preview"), new RedeemInvitationRequest(invite.Token));
        if (response.StatusCode == HttpStatusCode.Unauthorized) throw new InvalidOperationException("This invitation has expired or was already used. Ask for a replacement.");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<InvitationPreview>() ?? throw new InvalidOperationException("Could not read the invitation details.");
    }
    public async Task AcceptAsync()
    {
        var invite = PendingInvite ?? throw new InvalidOperationException("Scan or paste an invitation first.");
        using var response = await http.PostAsJsonAsync(new Uri(invite.Server, "api/invitations/redeem"), new RedeemInvitationRequest(invite.Token));
        if (response.StatusCode == HttpStatusCode.Unauthorized) throw new InvalidOperationException("This invitation has expired or was already used. Ask the administrator for a new invitation.");
        response.EnsureSuccessStatusCode();
        var tokens = await response.Content.ReadFromJsonAsync<DeviceSessionTokens>() ?? throw new InvalidOperationException("The server returned no app session.");
        if (string.IsNullOrEmpty(tokens.AccessToken) || string.IsNullOrEmpty(tokens.RefreshToken)) throw new InvalidOperationException("The server returned an incomplete app session.");
        var connection = new DeviceConnection(Guid.NewGuid().ToString("N"), invite.Server.AbsoluteUri, tokens, DateTimeOffset.UtcNow.AddSeconds(tokens.ExpiresIn));
        await gate.WaitAsync();
        try
        {
            saved = new(connection.Id, saved.Sessions.Append(connection).ToArray());
            try { await SaveAsync(); }
            catch (Exception exception) when (exception is IOException or System.Security.Cryptography.CryptographicException)
            { Message = "Joined, but this phone could not save its access securely. Keep the app open and retry the connection step."; }
        }
        finally { gate.Release(); }
        PendingInvite = null; ShowJoin = false; NotifyChanged();
    }
    public HttpClient CreateApiClient(string id) => new(new SessionAuthorizationHandler(this, id, requestHandlerFactory?.Invoke() ?? new HttpClientHandler { AllowAutoRedirect = false })) { Timeout = TimeSpan.FromSeconds(65) };
    public async Task<string?> AccessTokenAsync(string id)
    {
        await gate.WaitAsync();
        try
        {
            var session = saved.Sessions.FirstOrDefault(value => value.Id == id);
            if (session is null || Resetting) throw new OperationCanceledException("App access was cleared.");
            if (session.ExpiresAt > DateTimeOffset.UtcNow.AddSeconds(30)) return session.Tokens.AccessToken;
            using var response = await http.PostAsJsonAsync(new Uri(new Uri(session.Server), "api/auth/refresh"), new RefreshSessionRequest(session.Tokens.RefreshToken));
            if (!response.IsSuccessStatusCode) throw new HttpRequestException("Your app session has expired. Join again using a new invitation.", null, response.StatusCode);
            var tokens = await response.Content.ReadFromJsonAsync<DeviceSessionTokens>() ?? throw new HttpRequestException("The session could not be refreshed.");
            Replace(session with { Tokens = tokens, ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(tokens.ExpiresIn) }); await SaveAsync(); return tokens.AccessToken;
        }
        finally { gate.Release(); }
    }
    public async Task RefreshMembershipAsync()
    {
        var current = Active ?? throw new InvalidOperationException("Join a server first.");
        using var client = CreateApiClient(current.Id); var root = new Uri(current.Server);
        var account = await client.GetFromJsonAsync<LocalAccountSummary>(new Uri(root, "api/auth/me"));
        using var response = await client.GetAsync(new Uri(root, "api/households/current"));
        if (response.StatusCode != HttpStatusCode.NotFound) response.EnsureSuccessStatusCode();
        var household = response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<Household>() : null;
        await gate.WaitAsync();
        try
        {
            var latest = saved.Sessions.FirstOrDefault(value => value.Id == current.Id);
            if (latest is null) return;
            Replace(latest with { Account = account, HouseholdId = household?.Id, HouseholdName = household?.Name, MembershipKnown = true }); await SaveAsync();
        }
        finally { gate.Release(); }
        NotifyChanged();
    }
    public async Task CreateHouseholdAsync(string name)
    {
        var current = Active ?? throw new InvalidOperationException("Join a server first.");
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100) throw new InvalidOperationException("Enter a household name of 1–100 characters.");
        using var client = CreateApiClient(current.Id);
        using var response = await client.PostAsJsonAsync(new Uri(new Uri(current.Server), "api/households"), new SaveHouseholdRequest { Name = name.Trim() });
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("The household could not be created. Check your permissions and connection.");
        await RefreshMembershipAsync();
    }
    public async Task CompleteMapsAsync(bool reviewed = true)
    {
        await gate.WaitAsync();
        try { if (Active is { } active) { Replace(active with { MapsReviewed = reviewed }); await SaveAsync(); } }
        finally { gate.Release(); }
        NotifyChanged();
    }
    public async Task CompleteResourcesAsync()
    {
        await gate.WaitAsync();
        try { if (Active is { } active) { Replace(active with { ResourcesReviewed = true }); await SaveAsync(); } }
        finally { gate.Release(); }
        NotifyChanged();
    }
    public async Task SelectAsync(string id)
    {
        await gate.WaitAsync();
        try
        {
            if (!saved.Sessions.Any(value => value.Id == id)) throw new InvalidOperationException("Unknown saved household.");
            var previous = saved;
            saved = saved with { ActiveId = id };
            try { await SaveAsync(); } catch { saved = previous; throw; }
            ShowJoin = false; PendingInvite = null;
        }
        finally { gate.Release(); }
        NotifyChanged();
    }
    public Uri ServerFor(string id) => new(saved.Sessions.FirstOrDefault(value => value.Id == id)?.Server
        ?? throw new OperationCanceledException("App access was cleared."));
    public void BeginReset() { Resetting = true; NotifyChanged(); }
    public async Task ClearAsync()
    {
        await gate.WaitAsync();
        try { storage.Clear(); saved = new(null, []); PendingInvite = null; ShowJoin = false; Message = null; }
        finally { Resetting = false; gate.Release(); }
        NotifyChanged();
    }
    private void Replace(DeviceConnection connection) => saved = saved with { Sessions = saved.Sessions.Select(value => value.Id == connection.Id ? connection : value).ToArray() };
    private async Task SaveAsync() { await storage.WriteAsync(JsonSerializer.Serialize(saved)); Message = null; }
}
internal sealed class SessionAuthorizationHandler(AppConnection connection, string sessionId, HttpMessageHandler inner) : DelegatingHandler(inner)
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (request.RequestUri is null || !connection.ServerFor(sessionId).IsBaseOf(request.RequestUri))
            throw new InvalidOperationException("App credentials cannot be sent to a different server.");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await connection.AccessTokenAsync(sessionId));
        return await base.SendAsync(request, ct);
    }
}
