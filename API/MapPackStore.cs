using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Net.Http.Headers;
using PrepperApiModels;
internal sealed class MapPackStore(IConfiguration configuration, IHostEnvironment environment)
{
    public string DirectoryPath { get; } = Path.GetFullPath(configuration["Maps:Directory"]
        ?? Path.Combine(environment.ContentRootPath, "..", "data", "maps"));
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public async Task<OfflineMapRegion[]> ListAsync(CancellationToken ct)
    {
        var manifest = Path.Combine(DirectoryPath, "catalogue.json");
        if (!File.Exists(manifest)) return [];
        await using var source = File.OpenRead(manifest);
        var definitions = await JsonSerializer.DeserializeAsync<MapRegionDefinition[]>(source, Json, ct) ?? [];
        var result = new List<OfflineMapRegion>();
        foreach (var definition in definitions)
        {
            if (!Valid(definition)) continue;
            var file = FilePath(definition.Id);
            if (!File.Exists(file) || !await HasHeaderAsync(file, ct)) continue;
            result.Add(new(definition.Id, definition.Name, definition.Version, definition.Sha256.ToLowerInvariant(), definition.Bounds,
                definition.MinZoom, definition.MaxZoom, definition.Attribution, new FileInfo(file).Length, $"api/maps/{definition.Id}/download"));
        }
        return result.ToArray();
    }
    public string FilePath(string id)
    {
        if (!Regex.IsMatch(id, "^[a-z0-9-]{1,64}$")) throw new ArgumentException("Invalid map region.");
        return Path.Combine(DirectoryPath, id + ".pmtiles");
    }
    private static bool Valid(MapRegionDefinition value) => value is not null && value.Bounds is not null
        && Regex.IsMatch(value.Id ?? "", "^[a-z0-9-]{1,64}$") && value.FileName == value.Id + ".pmtiles"
        && Regex.IsMatch(value.Sha256 ?? "", "^[a-fA-F0-9]{64}$") && value.MinZoom >= 0 && value.MaxZoom >= value.MinZoom && value.MaxZoom <= 30
        && double.IsFinite(value.Bounds.West) && double.IsFinite(value.Bounds.East) && double.IsFinite(value.Bounds.South) && double.IsFinite(value.Bounds.North)
        && value.Bounds.West >= -180 && value.Bounds.East <= 180 && value.Bounds.South >= -90 && value.Bounds.North <= 90
        && value.Bounds.West < value.Bounds.East && value.Bounds.South < value.Bounds.North;
    private static async Task<bool> HasHeaderAsync(string path, CancellationToken ct)
    {
        await using var file = File.OpenRead(path);
        if (file.Length < 127) return false;
        var header = new byte[8]; await file.ReadExactlyAsync(header, ct);
        return header.AsSpan(0, 7).SequenceEqual("PMTiles"u8) && header[7] == 3;
    }
}
internal static class MapPackEndpoints
{
    public static void MapOfflineMapEndpoints(this WebApplication app)
    {
        var maps = app.MapGroup("/api/maps").RequireAuthorization();
        maps.MapGet("", async (MapPackStore store, HttpResponse response, CancellationToken ct) =>
        { response.Headers.CacheControl = "no-store"; return Results.Ok(await store.ListAsync(ct)); });
        maps.MapMethods("/{id}/download", ["GET", "HEAD"], async (string id, MapPackStore store, CancellationToken ct) =>
        {
            var pack = (await store.ListAsync(ct)).FirstOrDefault(value => value.Id == id);
            return pack is null ? Results.NotFound() : Results.File(store.FilePath(id), "application/vnd.pmtiles", id + ".pmtiles",
                lastModified: new DateTimeOffset(File.GetLastWriteTimeUtc(store.FilePath(id))),
                entityTag: new EntityTagHeaderValue('"' + pack.Sha256 + '"'), enableRangeProcessing: true);
        });
    }
}
