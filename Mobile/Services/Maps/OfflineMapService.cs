using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using PrepperApiModels;
namespace Prepper;
internal sealed class OfflineMapService(AppConnection connection, string root)
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private CancellationTokenSource? running;
    public async Task<OfflineMapRegion[]> ListAsync(CancellationToken ct = default)
    {
        var active = connection.Active ?? throw new InvalidOperationException("Join a server first.");
        using var client = connection.CreateApiClient(active.Id);
        return await client.GetFromJsonAsync<OfflineMapRegion[]>(new Uri(new Uri(active.Server), "api/maps"), ct) ?? [];
    }
    public async Task<OfflineMapRegion[]> ListLocalAsync(CancellationToken ct = default)
    {
        if (!Directory.Exists(root)) return [];
        var result = new List<OfflineMapRegion>();
        foreach (var path in Directory.EnumerateFiles(root, "*.json"))
        {
            try
            {
                await using var file = File.OpenRead(path);
                var pack = await JsonSerializer.DeserializeAsync<OfflineMapRegion>(file, cancellationToken: ct);
                if (pack is not null && Valid(pack) && IsDownloaded(pack)) result.Add(pack);
            }
            catch (JsonException) { }
        }
        return result.ToArray();
    }
    public bool IsDownloaded(OfflineMapRegion pack)
    {
        if (!Valid(pack)) return false;
        try { return File.Exists(PathFor(pack)) && File.Exists(Path.Combine(root, pack.Sha256.ToLowerInvariant() + ".json")) && new FileInfo(PathFor(pack)).Length == pack.SizeBytes; }
        catch (IOException) { return false; }
    }
    private string PathFor(OfflineMapRegion pack) => Path.Combine(root, pack.Sha256.ToLowerInvariant() + ".pmtiles");
    private static bool Valid(OfflineMapRegion pack) => Regex.IsMatch(pack.Id ?? "", "^[a-z0-9-]{1,64}$")
        && Regex.IsMatch(pack.Sha256 ?? "", "^[a-fA-F0-9]{64}$") && pack.SizeBytes >= 127
        && pack.DownloadPath == $"api/maps/{pack.Id}/download";
    public async Task DownloadAsync(OfflineMapRegion pack, IProgress<(long Received, long Total)>? progress = null, CancellationToken ct = default)
    {
        if (!Valid(pack)) throw new InvalidOperationException("The server returned an invalid map pack.");
        var active = connection.Active ?? throw new InvalidOperationException("Join a server first.");
        await gate.WaitAsync(ct);
        var temporary = Path.Combine(root, Guid.NewGuid().ToString("N") + ".download");
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cancel.CancelAfter(TimeSpan.FromHours(2)); running = cancel;
        try
        {
            if (connection.Resetting) throw new OperationCanceledException();
            Directory.CreateDirectory(root);
            if (!IsDownloaded(pack))
            {
                using var client = connection.CreateApiClient(active.Id);
                using var response = await client.SendAsync(new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(active.Server), pack.DownloadPath)), HttpCompletionOption.ResponseHeadersRead, cancel.Token);
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength is { } length && length != pack.SizeBytes) throw new IOException("The map pack changed. Refresh the list and try again.");
                await using (var source = await response.Content.ReadAsStreamAsync(cancel.Token))
                await using (var destination = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 131072, true))
                {
                    var buffer = new byte[131072]; long received = 0; int count;
                    while ((count = await source.ReadAsync(buffer, cancel.Token)) != 0)
                    {
                        if (connection.Resetting) throw new OperationCanceledException();
                        received += count; if (received > pack.SizeBytes) throw new IOException("The map download exceeded the advertised size.");
                        await destination.WriteAsync(buffer.AsMemory(0, count), cancel.Token); progress?.Report((received, pack.SizeBytes));
                    }
                    if (received != pack.SizeBytes) throw new IOException("The map download was incomplete. Try again.");
                }
                await using (var file = File.OpenRead(temporary))
                {
                    var header = new byte[8]; await file.ReadExactlyAsync(header, cancel.Token);
                    if (!header.AsSpan(0, 7).SequenceEqual("PMTiles"u8) || header[7] != 3) throw new IOException("The downloaded file is not a supported PMTiles archive.");
                    file.Position = 0;
                    var hash = Convert.ToHexString(await SHA256.HashDataAsync(file, cancel.Token));
                    if (!hash.Equals(pack.Sha256, StringComparison.OrdinalIgnoreCase)) throw new IOException("The map checksum did not match. Try downloading again.");
                }
                File.Move(temporary, PathFor(pack), overwrite: true);
            }
            var metadataPath = Path.Combine(root, pack.Sha256.ToLowerInvariant() + ".json");
            var metadataTemp = temporary + ".json";
            try { await File.WriteAllTextAsync(metadataTemp, JsonSerializer.Serialize(pack), cancel.Token); File.Move(metadataTemp, metadataPath, overwrite: true); }
            finally { if (File.Exists(metadataTemp)) File.Delete(metadataTemp); }
            progress?.Report((pack.SizeBytes, pack.SizeBytes));
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); running = null; gate.Release(); }
    }
    public async Task CancelAndWaitAsync()
    {
        try { running?.Cancel(); } catch (ObjectDisposedException) { }
        await gate.WaitAsync(); gate.Release();
    }
}
internal static class MapDevelopmentLocation
{
#if DEBUG
    public static bool Enabled => true;
    public const double Latitude = 50.72, Longitude = -3.53;
#else
    public static bool Enabled => false;
    public const double Latitude = 0, Longitude = 0;
#endif
}
