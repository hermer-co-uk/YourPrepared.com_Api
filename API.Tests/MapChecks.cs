using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using PrepperApiModels;
internal static partial class AccountChecks
{
    private static async Task CheckMapsAsync()
    {
        var directory = Path.Combine(Path.GetTempPath(), "yourprepared-maps-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var bytes = new byte[512]; "PMTiles"u8.CopyTo(bytes); bytes[7] = 3;
        await File.WriteAllBytesAsync(Path.Combine(directory, "devon.pmtiles"), bytes);
        var definition = new MapRegionDefinition("devon", "Devon test", "devon.pmtiles", "fixture", Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
            new MapBounds(-4.8, 50.15, -2.85, 51.3), 0, 13, "© OpenStreetMap contributors");
        await File.WriteAllTextAsync(Path.Combine(directory, "catalogue.json"), JsonSerializer.Serialize(new[] { definition }));
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders(); builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration["Maps:Directory"] = directory;
        builder.Services.AddSingleton<MapPackStore>();
        builder.Services.AddAuthentication("maps").AddScheme<AuthenticationSchemeOptions, LlmFixtureAuthentication>("maps", _ => { });
        builder.Services.AddAuthorization();
        await using var app = builder.Build();
        app.UseAuthentication(); app.UseAuthorization(); app.MapOfflineMapEndpoints(); await app.StartAsync();
        try
        {
            using var anonymous = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            using var client = new HttpClient { BaseAddress = anonymous.BaseAddress };
            client.DefaultRequestHeaders.Add("X-Test-Account", "a");
            Check((await anonymous.GetAsync("/api/maps")).StatusCode == HttpStatusCode.Unauthorized, "Map-pack discovery requires app authentication.");
            var packs = (await client.GetFromJsonAsync<OfflineMapRegion[]>("/api/maps"))!;
            Check(packs.Length == 1 && packs[0].SizeBytes == bytes.Length && packs[0].Bounds.Contains(50.72, -3.53), "The server advertises the installed Devon pack, size and coverage.");
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/maps/devon/download");
            request.Headers.Range = new RangeHeaderValue(0, 7);
            var ranged = await client.SendAsync(request);
            Check(ranged.StatusCode == HttpStatusCode.PartialContent && (await ranged.Content.ReadAsByteArrayAsync()).Length == 8,
                "PMTiles hosting supports HTTP byte-range requests.");
            var head = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, "/api/maps/devon/download"));
            Check(head.IsSuccessStatusCode && head.Content.Headers.ContentLength == bytes.Length, "Map-pack HEAD requests report the full file size.");
            Check((await client.GetAsync("/api/maps/missing/download")).StatusCode == HttpStatusCode.NotFound, "Unknown map IDs cannot access arbitrary files.");
            await File.WriteAllTextAsync(Path.Combine(directory, "catalogue.json"), JsonSerializer.Serialize(new[] { definition with { FileName = "../secret.pmtiles" } }));
            Check((await client.GetFromJsonAsync<OfflineMapRegion[]>("/api/maps"))!.Length == 0, "Map manifests cannot publish files outside the map directory.");
            var contentRoot = Environment.GetEnvironmentVariable("PrepperTestContentRoot") ?? Path.GetFullPath(Path.Combine(Path.GetDirectoryName(SourceFile())!, "..", "API"));
            var actualDirectory = Path.GetFullPath(Path.Combine(contentRoot, "..", "data", "maps"));
            if (File.Exists(Path.Combine(actualDirectory, "devon.pmtiles")))
            {
                var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Maps:Directory"] = actualDirectory }).Build();
                Check((await new MapPackStore(config, app.Environment).ListAsync(default)).Any(value => value.Id == "devon" && value.SizeBytes > 1000000),
                    "The real extracted Devon archive is recognised by the server.");
            }
        }
        finally
        {
            await app.StopAsync();
            if (!Path.GetFullPath(directory).StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase)
                || !Path.GetFileName(directory).StartsWith("yourprepared-maps-test-")) throw new Exception("Unsafe fixture cleanup path.");
            Directory.Delete(directory, true);
        }
    }
}
