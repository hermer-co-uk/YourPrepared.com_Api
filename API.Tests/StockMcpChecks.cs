using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using ModelContextProtocol.Client;
using MongoDB.Bson;
using MongoDB.Driver;
using PrepperApiModels;

internal static partial class AccountChecks
{
    private static async Task CheckStockMcpAsync(IMongoClient mongo)
    {
        // A fresh test host keeps MCP sign-ins independent of the account throttling checks.
        await using var factory = Factory(mongo, false);
        using var member = Client(factory);
        using var outsider = Client(factory);
        using var anonymous = Client(factory);
        Check((await anonymous.PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 1, method = "tools/list" })).StatusCode == HttpStatusCode.Unauthorized,
            "Anonymous MCP requests are rejected.");
        var memberTokens = await Login(member, "TestPassphrase123!");
        member.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", memberTokens.AccessToken);
        var signedIn = await outsider.PostAsJsonAsync("/api/auth/login", new LocalLoginRequest { UserName = "outsider", Password = "OutsiderPassphrase123!" });
        signedIn.EnsureSuccessStatusCode();
        var outsiderTokens = (await signedIn.Content.ReadFromJsonAsync<SessionTokens>())!;
        outsider.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", outsiderTokens.AccessToken);
        var database = mongo.GetDatabase("prepper");
        var before = await database.GetCollection<BsonDocument>("stockLots").Find(FilterDefinition<BsonDocument>.Empty).Sort(new BsonDocument("_id", 1)).ToListAsync();
        await using var client = await McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions {
            Endpoint = new Uri(member.BaseAddress!, "/mcp"), TransportMode = HttpTransportMode.StreamableHttp }, member, ownsHttpClient: false));
        var tools = await client.ListToolsAsync();
        Check(tools.Count == 1 && tools[0].Name == "list_stock" && tools[0].ProtocolTool.Annotations?.ReadOnlyHint == true,
            "MCP exposes only the read-only stock tool.");
        var result = await client.CallToolAsync("list_stock", new Dictionary<string, object?> { ["limit"] = 1 });
        Check(result.IsError != true, "A household member can read stock over MCP.");
        var page = JsonSerializer.Deserialize<AccountStockPage>(result.StructuredContent!.Value.GetRawText(), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Check(page.Items.Length == 1 && page.NextOffset == 1 && page.Items[0].Quantity > 0,
            "MCP stock results paginate and return remaining quantities.");
        var invalid = await client.CallToolAsync("list_stock", new Dictionary<string, object?> { ["limit"] = 101 });
        Check(invalid.IsError == true, "MCP enforces bounded page sizes.");
        await using var otherClient = await McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions {
            Endpoint = new Uri(outsider.BaseAddress!, "/mcp"), TransportMode = HttpTransportMode.StreamableHttp }, outsider, ownsHttpClient: false));
        var denied = await otherClient.CallToolAsync("list_stock", new Dictionary<string, object?>());
        Check(denied.IsError == true && !JsonSerializer.Serialize(denied).Contains(page.Items[0].Id),
            "An unrelated account cannot read the household's stock through MCP.");
        var after = await database.GetCollection<BsonDocument>("stockLots").Find(FilterDefinition<BsonDocument>.Empty).Sort(new BsonDocument("_id", 1)).ToListAsync();
        Check(before.SequenceEqual(after), "MCP stock reads do not change inventory.");
    }
}