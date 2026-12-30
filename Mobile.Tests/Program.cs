using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Security.Cryptography;
using Prepper;
using PrepperApiModels;

Check(NativeStartup.Root(false,false,false,false,false,false,false)=="loading", "Native navigation waits for saved device access before choosing the root.");
Check(NativeStartup.Root(true,true,true,true,true,true,true)=="resetting", "Reset replaces the active navigation context before clearing data.");
Check(NativeStartup.Root(true,false,false,false,false,false,false)=="welcome", "An unjoined device opens the native welcome page.");
Check(NativeStartup.Root(true,false,true,true,true,true,true)=="home", "A previously configured connection opens Home offline.");
foreach(var missing in Enumerable.Range(0,4))
{
    var flags=new[]{true,true,true,true};flags[missing]=false;
    Check(NativeStartup.Root(true,false,true,flags[0],flags[1],flags[2],flags[3])=="setup", "Incomplete connection setup cannot be bypassed by native navigation.");
}
foreach(var screen in NativeScreenCatalog.Screens)
    Check(NativeRoutes.Resolve(screen.Route) is not null, "Native screen guide resolves "+screen.Id+" "+screen.Title+".");
Check(!NativeRoutes.Resolve("/product/item").IsPublic && !NativeRoutes.Resolve("/people").IsPublic && NativeRoutes.Resolve("/onboarding/people").IsPublic, "Household screens retain the connection gate while the setup tour remains public.");
Check(NativeRoutes.Resolve("/locations/Ben%27s%20Tesla").Value=="Ben's Tesla" && NativeRoutes.Resolve("/people/a/invite").Value=="a", "Native routes preserve location names and person identity.");
foreach(var invalid in new[]{"/unknown", "/add/invalid", "/onboarding/invalid", "/invalid/place/edit"})
{
    try{NativeRoutes.Resolve(invalid);throw new Exception("Unknown native route accepted");}
    catch(InvalidOperationException){Check(true,"Unknown native routes are rejected.");}
}

var token = new string('A', 43);
var link = "yourprepared://join?server=" + Uri.EscapeDataString("http://server-a.test/base/") + "&token=" + token;
Check(InvitationLink.TryParse(link, out var parsed) && parsed!.Server.AbsoluteUri == "http://server-a.test/base/", "Invitation parser preserves the server base path.");
foreach (var invalid in new[] { "1234567890", "https://example.com", link + "&token=duplicate", link.Replace("http%3A", "file%3A"), link.Replace(token, "bad") })
    Check(!InvitationLink.TryParse(invalid, out _), "Invalid or ambiguous invitations are rejected.");
var storage = new MemoryStorage();
var state = new ServerState();
using var raw = new HttpClient(new FixtureHandler(state));
var connection = new AppConnection(storage, raw, () => new FixtureHandler(state));
await connection.InitializeAsync();
Check(connection.Active is null, "Fresh app starts without implicit development-server access.");
connection.OpenInvitation(link);
connection.OpenInvitation("invalid");
Check(connection.PendingInvite is null && connection.ShowJoin, "An invalid replacement invitation clears the previously previewed credential.");
connection.OpenInvitation(link);
var preview = await connection.PreviewAsync();
Check(preview.Name == "Grandma" && state.Redeems == 0, "Invitation preview does not redeem the invite.");
await connection.AcceptAsync();
var first = connection.Active!;
Check(state.Redeems == 1 && storage.Value!.Contains("access-A"), "Joining saves the returned device session.");
await connection.RefreshMembershipAsync();
Check(connection.Active!.Account!.CanCreateHousehold && connection.Active.HouseholdId is null, "A first invited owner is directed to app household setup.");
await connection.CreateHouseholdAsync("My household");
Check(connection.Active!.HouseholdName == "My household", "The invited owner can create and load their household.");
await connection.CompleteResourcesAsync();
var callsBeforeRelaunch = state.Calls.Count;
var relaunched = new AppConnection(storage, raw, () => new FixtureHandler(state));
await relaunched.InitializeAsync();
Check(relaunched.Active!.ResourcesReviewed && relaunched.Active.HouseholdId is not null && state.Calls.Count == callsBeforeRelaunch,
    "A saved app session restores offline without making a network request.");
var secondLink = link.Replace("server-a", "server-b").Replace(token, new string('B', 43));
connection.OpenInvitation(secondLink);
await connection.AcceptAsync();
var second = connection.Active!;
Check(connection.Sessions.Count == 2 && first.Id != second.Id, "Joining another server preserves the previous session.");
using (var secondHttp = connection.CreateApiClient(second.Id))
{
    await secondHttp.GetAsync(new Uri(new Uri(second.Server), "api/auth/me"));
    Check(state.Calls.Last().Token == "access-B", "Requests use the selected connection's token.");
    try { await secondHttp.GetAsync("https://other.test/api/auth/me"); throw new Exception("Credential leak guard failed"); }
    catch (InvalidOperationException) { Check(true, "Credentials cannot be forwarded to another server."); }
}
await connection.SelectAsync(first.Id);
Check(connection.Active!.Id == first.Id, "Previously joined households remain selectable.");
// Force token expiry in the stored session and confirm concurrent requests share one refresh.
var stored = JsonSerializer.Deserialize<DeviceConnections>(storage.Value!)!;
storage.Value = JsonSerializer.Serialize(stored with { Sessions = stored.Sessions.Select(value => value.Id == first.Id ? value with { ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1) } : value).ToArray() });
var expired = new AppConnection(storage, raw, () => new FixtureHandler(state));
await expired.InitializeAsync();
var tokens = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => expired.AccessTokenAsync(first.Id)));
Check(state.Refreshes == 1 && tokens.All(value => value == "refreshed-A"), "Concurrent expired-session requests perform one persisted refresh.");
var expiredLink = link.Replace(token, new string('X', 43));
expired.OpenInvitation(expiredLink);
try { await expired.AcceptAsync(); throw new Exception("Expired invite accepted"); }
catch (InvalidOperationException) { Check(expired.Active!.Id == first.Id, "Failed invitations preserve existing app access."); }
#if DEBUG
Check(MapDevelopmentLocation.Enabled && ServerState.MapPack.Bounds.Contains(MapDevelopmentLocation.Latitude, MapDevelopmentLocation.Longitude), "Debug mock location is inside the Devon test region.");
#else
Check(!MapDevelopmentLocation.Enabled, "Release builds do not enable simulated GPS.");
#endif
var mapDirectory = Path.Combine(Path.GetTempPath(), "yourprepared-maps-test-" + Guid.NewGuid().ToString("N"));
try
{
    var maps = new OfflineMapService(connection, mapDirectory);
    var packs = await maps.ListAsync();
    await maps.DownloadAsync(packs.Single());
    Check(maps.IsDownloaded(packs[0]) && (await maps.ListLocalAsync()).Length == 1, "Map downloads verify their checksum and remain discoverable offline.");
    try { await maps.DownloadAsync(packs[0] with { Sha256 = new string('0', 64) }); throw new Exception("Bad map hash was accepted"); }
    catch (IOException) { Check(!Directory.EnumerateFiles(mapDirectory, "*.download").Any(), "Failed checksum verification removes partial downloads."); }
    using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
    try { await maps.DownloadAsync(packs[0], ct: cancelled.Token); throw new Exception("Cancelled map download ran"); }
    catch (OperationCanceledException) { Check(true, "Map downloads can be cancelled."); }
    await connection.CompleteMapsAsync();
    Check(connection.Active!.MapsReviewed, "The map wizard step is persisted for the active connection.");
}
finally
{
    if (!Path.GetFullPath(mapDirectory).StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase)
        || !Path.GetFileName(mapDirectory).StartsWith("yourprepared-maps-test-")) throw new Exception("Unsafe fixture cleanup path.");
    if (Directory.Exists(mapDirectory)) Directory.Delete(mapDirectory, true);
}
await CashOfflineChecks.Run(connection,state,first.Id,second.Id);
var screenDirectory = Path.Combine(Path.GetTempPath(), "yourprepared-screens-test-" + Guid.NewGuid().ToString("N"));
try
{
    var workspace = new ScreenWorkspace(connection, screenDirectory);
    await connection.SelectAsync(first.Id);
    await workspace.SaveLocationAsync(new("place-a", "Home A", "Test place", "fixed"));
    await workspace.SavePersonAsync(new("person-a", "Person A", "adult", "readOnly", ["place-a"], []));
    await connection.SelectAsync(second.Id);
    Check(workspace.Data.Locations.Length == 0 && workspace.Data.People.Length == 0, "Connection changes immediately hide another household's screen drafts.");
    await workspace.SaveLocationAsync(new("place-b", "Home B", "Test place", "fixed"));
    await connection.SelectAsync(first.Id);
    var beforeDraftReads = state.Calls.Count;
    var restoredWorkspace = new ScreenWorkspace(connection, screenDirectory);
    await restoredWorkspace.LoadAsync();
    Check(restoredWorkspace.Data.Locations.Single().Name == "Home A" && restoredWorkspace.Data.People.Single().Name == "Person A", "Screen drafts round-trip locally and stay isolated per connection.");
    await restoredWorkspace.RemovePersonAsync("person-a");
    Check(restoredWorkspace.Data.People.Length == 0 && state.Calls.Count == beforeDraftReads, "Editing screen drafts makes no server requests.");
    var resettingWorkspace = new ScreenWorkspace(expired, screenDirectory);
    await resettingWorkspace.LoadAsync();
    expired.BeginReset();
    try { await resettingWorkspace.SaveLocationAsync(new("blocked", "Blocked", "", "fixed")); throw new Exception("Draft save ran during reset"); }
    catch(OperationCanceledException) { Check(true, "Reset prevents screen drafts from being written again."); }
}
finally
{
    if (!Path.GetFullPath(screenDirectory).StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase)
        || !Path.GetFileName(screenDirectory).StartsWith("yourprepared-screens-test-")) throw new Exception("Unsafe fixture cleanup path.");
    if (Directory.Exists(screenDirectory)) Directory.Delete(screenDirectory, true);
}
expired.BeginReset();
await expired.ClearAsync();
Check(storage.Value is null && expired.Active is null && expired.Sessions.Count == 0 && expired.PendingInvite is null, "Reset clears device credentials, sessions and pending invitations.");
Check(state.Calls.All(call => !call.Path.EndsWith("/api/reset")), "Local reset never calls the server reset endpoint.");
try { await expired.AccessTokenAsync(first.Id); throw new Exception("Old session remained usable"); }
catch (OperationCanceledException) { Check(true, "Cleared sessions cannot authorize requests."); }

var label = new NutritionLabelDraft(null, null, "50 g", 300, null);
var facts = label.ToNutrition("400 g");
Check(facts.CaloriesPerServing == 150 && facts.ServingsPerItem == 8, "Nutrition converts explicit per-100g values using the printed serving and package sizes.");
var food = new Product("123", "Food fixture", Brands: null, Quantity: "400 g", Nutrition: facts);
Check(FoodEnergy.Kcal(food, 2, "each") == 2400, "Preparedness calories use calories per serving multiplied by servings per item and quantity.");
var unknown = new NutritionLabelDraft(125, null, null, null, null).ToNutrition(null);
Check(unknown.ServingsPerItem is null && FoodEnergy.Kcal(food with { Quantity = null, Nutrition = unknown }, 1, "each") is null,
    "Unknown servings per item remain unknown rather than assuming one serving.");
Check(label.ToNutrition("2 x 100 g").ServingsPerItem == 4, "Explicit multipack sizes are converted to servings per item.");
Check(label.ToNutrition("400 ml").ServingsPerItem is null, "Serving derivation does not mix mass and volume.");
Check(!new NutritionLabelDraft(-1, 2, "50 g", null, null).IsUsable && !new NutritionLabelDraft(125, 0, null, null, null).IsUsable,
    "Negative calories and zero servings are rejected.");

static void Check(bool value, string description) { if (!value) throw new Exception(description); Console.WriteLine("PASS: " + description); }
sealed class MemoryStorage : IDeviceSessionStorage
{
    public string? Value;
    public Task<string?> ReadAsync() => Task.FromResult(Value);
    public Task WriteAsync(string value) { Value = value; return Task.CompletedTask; }
    public void Clear() => Value = null;
}
sealed class ServerState
{
    public static byte[] MapBytes { get; } = MakeMap();
    public static OfflineMapRegion MapPack { get; } = new("devon", "Devon test", "fixture", Convert.ToHexString(SHA256.HashData(MapBytes)).ToLowerInvariant(), new(-4.8, 50.15, -2.85, 51.3), 0, 13, "© OpenStreetMap contributors", MapBytes.Length, "api/maps/devon/download");
    private static byte[] MakeMap() { var bytes = new byte[512]; "PMTiles"u8.CopyTo(bytes); bytes[7] = 3; return bytes; }
    public int Redeems, Refreshes;
    public bool CashOffline;
    public CashOverview? Cash;
    public bool CreatedHousehold;
    public List<(string Path, string? Token)> Calls = [];
}
sealed class FixtureHandler(ServerState state) : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var path = request.RequestUri!.AbsolutePath;
        state.Calls.Add((path, request.Headers.Authorization?.Parameter));
        if(path.Contains("/api/cash")){if(state.CashOffline)throw new HttpRequestException("Offline fixture");if(path.EndsWith("/api/cash"))return Json(state.Cash!);return new(HttpStatusCode.Forbidden);}
        if (path.EndsWith("/api/maps")) return Json(new[] { ServerState.MapPack });
        if (path.EndsWith("/api/maps/devon/download")) return new(HttpStatusCode.OK) { Content = new ByteArrayContent(ServerState.MapBytes) };
        if (path.EndsWith("/invitations/preview")) return Json(new InvitationPreview("Grandma", "fullControl", []));
        if (path.EndsWith("/invitations/redeem"))
        {
            var body = await request.Content!.ReadFromJsonAsync<RedeemInvitationRequest>(ct);
            if (body!.Token.StartsWith('X')) return new(HttpStatusCode.Unauthorized);
            state.Redeems++; var name = body.Token[0];
            return Json(new DeviceSessionTokens("access-" + name, "refresh-" + name, 3600));
        }
        if (path.EndsWith("/auth/refresh")) { state.Refreshes++; return Json(new DeviceSessionTokens("refreshed-A", "new-refresh-A", 3600)); }
        if (path.EndsWith("/auth/me")) return Json(new LocalAccountSummary("person", "nickname", false) { CanCreateHousehold = true });
        if (path.EndsWith("/households") && request.Method == HttpMethod.Post) { state.CreatedHousehold = true; return Json(new { }); }
        if (path.EndsWith("/households/current")) return !state.CreatedHousehold ? new(HttpStatusCode.NotFound) : Json(new Household("household", "My household", "person", "stash", DateTime.UtcNow, []));
        return new(HttpStatusCode.NotFound);
    }
    private static HttpResponseMessage Json(object body) => new(HttpStatusCode.OK) { Content = JsonContent.Create(body) };
}






