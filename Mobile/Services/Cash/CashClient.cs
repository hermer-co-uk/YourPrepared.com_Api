using System.Net.Http.Json;
using System.Text.Json;
using PrepperApiModels;
namespace Prepper;

internal sealed record CashOverviewRead(CashOverview Overview, bool Offline);
internal sealed class CashClient
{
    private readonly AppConnection connection;
    private readonly string root;
    private readonly SemaphoreSlim files = new(1, 1);
    private long lockVersion;
    public long LockVersion => Interlocked.Read(ref lockVersion);
    public event Action? Locked;
    public CashClient(AppConnection connection, string root)
    {
        this.connection = connection; this.root = root;
        connection.Changed += Lock;
    }
    public void Lock() { Interlocked.Increment(ref lockVersion); Locked?.Invoke(); }
    private DeviceConnection Active => !connection.Resetting ? connection.Active ?? throw new InvalidOperationException("Join a household first.") : throw new OperationCanceledException();
    private void Current(string id) { if (connection.Resetting || connection.Active?.Id != id) throw new OperationCanceledException(); }
    private string PathFor(string id)
    {
        if (id.Length != 32 || !id.All(char.IsAsciiHexDigit)) throw new IOException("Invalid cash cache identity.");
        return Path.Combine(root, id + ".json");
    }
    public async Task TrySyncAsync()
    {
        try { await LoadAsync(); }
        catch (Exception error) when (error is IOException or HttpRequestException or OperationCanceledException or PrepperApiException or JsonException) { /* The cash page shows connection errors when opened. */ }
    }
    public async Task<CashOverviewRead> LoadAsync()
    {
        var active = Active;
        await files.WaitAsync();
        try
        {
            Current(active.Id);
            try
            {
                using var client = connection.CreateApiClient(active.Id);
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                using var response = await client.GetAsync(new Uri(new Uri(active.Server), "api/cash"), timeout.Token);
                var overview = await Read<CashOverview>(response);
                Current(active.Id);
                Directory.CreateDirectory(root);
                var path = PathFor(active.Id); var temporary = path + ".tmp";
                await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(overview));
                File.Move(temporary, path, true);
                if (!overview.CanViewLocations) Lock();
                return new(overview, false);
            }
            catch (PrepperApiException denied) when (denied.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
            {
                Current(active.Id);
                var path = PathFor(active.Id);
                if (File.Exists(path)) File.Delete(path);
                Lock();
                throw;
            }
            catch (Exception error) when (Unavailable(error))
            {
                Current(active.Id);
                var path = PathFor(active.Id);
                if (!File.Exists(path)) throw new IOException("Connect to the API to load the household cash total.");
                var cached = JsonSerializer.Deserialize<CashOverview>(await File.ReadAllTextAsync(path)) ?? throw new IOException("The saved cash total could not be read.");
                // Offline hints require the last synced location grant and a PIN-encrypted envelope.
                return new(cached with { Stashes = cached.CanViewLocations ? cached.Stashes.Where(v => v.PinProtected && v.OfflineHint is not null).ToArray() : [], CanManageCash = false, CanManageAccess = false }, true);
            }
        }
        finally { files.Release(); }
    }
    public Task<CashStashSummary> CreateAsync(CreateCashStashRequest request) => Send<CashStashSummary>(HttpMethod.Post, "stashes", request);
    public Task<CashStashSummary> AdjustAsync(string id, AdjustCashRequest request) => Send<CashStashSummary>(HttpMethod.Post, "stashes/" + Uri.EscapeDataString(id) + "/adjust", request);
    public async Task<CashLocationHint> RevealAsync(string id, string? pin)
    {
        try { return await Send<CashLocationHint>(HttpMethod.Post, "stashes/" + Uri.EscapeDataString(id) + "/location", new RevealCashHintRequest { Pin = pin }); }
        catch (Exception error) when (Unavailable(error)) { return await RevealOffline(id, pin); }
    }
    private sealed record PinAttempt(int Failures, DateTimeOffset? LockedUntil);
    private async Task<CashLocationHint> RevealOffline(string id, string? pin)
    {
        var active = Active;
        await files.WaitAsync();
        try
        {
            Current(active.Id);
            var cachedPath = PathFor(active.Id);
            if (!File.Exists(cachedPath)) throw new IOException("Sync cash once while online before unlocking offline.");
            var cached = JsonSerializer.Deserialize<CashOverview>(await File.ReadAllTextAsync(cachedPath));
            var summary = cached?.CanViewLocations == true ? cached.Stashes.FirstOrDefault(s => s.Id == id) : null;
            if (summary?.OfflineHint is null) throw new InvalidOperationException("No permitted, PIN-protected hint is saved for offline use. Connect and sync cash first.");
            var attemptsPath = cachedPath + ".attempts";
            var attempts = File.Exists(attemptsPath) ? JsonSerializer.Deserialize<Dictionary<string, PinAttempt>>(await File.ReadAllTextAsync(attemptsPath)) ?? [] : [];
            var previous = attempts.GetValueOrDefault(id);
            if (previous?.LockedUntil > DateTimeOffset.UtcNow) throw new InvalidOperationException("Too many incorrect PINs. Try again in five minutes.");
            try
            {
                var hint = await Task.Run(() => CashHintProtection.Open(pin ?? "", summary.OfflineHint, id));
                Current(active.Id);
                attempts.Remove(id); await SaveAttempts(attemptsPath, attempts);
                return new(hint);
            }
            catch (System.Security.Cryptography.CryptographicException)
            {
                var failures = previous?.LockedUntil is null ? (previous?.Failures ?? 0) + 1 : 1;
                attempts[id] = new(failures, failures >= 5 ? DateTimeOffset.UtcNow.AddMinutes(5) : null);
                await SaveAttempts(attemptsPath, attempts);
                throw new PrepperApiException(System.Net.HttpStatusCode.Forbidden, "The PIN is incorrect.");
            }
        }
        finally { files.Release(); }
    }
    private static async Task SaveAttempts(string path, Dictionary<string, PinAttempt> attempts)
    {
        await File.WriteAllTextAsync(path + ".tmp", JsonSerializer.Serialize(attempts));
        File.Move(path + ".tmp", path, true);
    }
    public Task<CashAccessMember[]> MembersAsync() => Send<CashAccessMember[]>(HttpMethod.Get, "access");
    public Task GrantAsync(string id, bool allow) => Send<object>(HttpMethod.Put, "access/" + Uri.EscapeDataString(id), new CashAccessRequest(allow));
    private async Task<T> Send<T>(HttpMethod method, string path, object? data = null)
    {
        var active = Active;
        using var client = connection.CreateApiClient(active.Id);
        using var request = new HttpRequestMessage(method, new Uri(new Uri(active.Server), "api/cash/" + path));
        if (data is not null) request.Content = JsonContent.Create(data, data.GetType());
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var response = await client.SendAsync(request, timeout.Token);
        Current(active.Id);
        if (response.StatusCode == System.Net.HttpStatusCode.NoContent) return default!;
        return await Read<T>(response);
    }
    private static bool Unavailable(Exception error) => error is HttpRequestException or TaskCanceledException || error is PrepperApiException api && (int)api.StatusCode >= 500;
    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            var message = "Cash request failed (HTTP " + (int)response.StatusCode + ").";
            try { using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()); if (json.RootElement.ValueKind == JsonValueKind.Object && json.RootElement.TryGetProperty("title", out var title)) message = title.GetString() ?? message; else if (json.RootElement.ValueKind == JsonValueKind.String) message = json.RootElement.GetString() ?? message; }
            catch (JsonException) { }
            throw new PrepperApiException(response.StatusCode, message);
        }
        return await response.Content.ReadFromJsonAsync<T>() ?? throw new IOException("The cash response could not be read.");
    }
    public async Task WaitForIdleAsync() { await files.WaitAsync(); files.Release(); }
}





