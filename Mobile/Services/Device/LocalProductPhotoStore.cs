using System.Security.Cryptography;
using System.Text;

namespace Prepper;

internal sealed class LocalProductPhotoStore(string? root = null, AppConnection? connection = null)
{
    private const int MaxBytes = 5 * 1024 * 1024;
    private readonly string _root = root ?? Path.Combine(FileSystem.AppDataDirectory, "product-photos");
    public event Action<string, string>? Changed;

    public async Task<string?> ReadAsync(Uri server, string productId)
    {
        var path = PhotoPath(server, productId);
        if (!File.Exists(path) || new FileInfo(path).Length > MaxBytes) return null;
        var bytes = await File.ReadAllBytesAsync(path);
        return Mime(bytes) is { } mime ? $"data:{mime};base64,{Convert.ToBase64String(bytes)}" : null;
    }

    public async Task SaveAsync(Uri server, string productId, Stream photo)
    {
        using var output = new MemoryStream();
        var buffer = new byte[81920];
        int count;
        while ((count = await photo.ReadAsync(buffer)) > 0)
        {
            if (output.Length + count > MaxBytes) throw new IOException("Choose a photo under 5 MB.");
            await output.WriteAsync(buffer.AsMemory(0, count));
        }
        await SaveBytesAsync(server, productId, output.ToArray());
    }

    public async Task SaveDataUrlAsync(Uri server, string productId, string photo)
    {
        if (photo.Length > MaxBytes * 4 / 3 + 128) throw new IOException("Choose a photo under 5 MB.");
        var comma = photo.IndexOf(',');
        if (comma < 0 || !photo.StartsWith("data:image/", StringComparison.Ordinal)) throw new IOException("Invalid photo.");
        byte[] bytes;
        try { bytes = Convert.FromBase64String(photo[(comma + 1)..]); }
        catch (FormatException exception) { throw new IOException("Invalid photo.", exception); }
        await SaveBytesAsync(server, productId, bytes);
    }

    private async Task SaveBytesAsync(Uri server, string productId, byte[] bytes)
    {
        if (bytes.Length > MaxBytes || Mime(bytes) is null) throw new IOException("Use a JPEG, PNG or WebP photo under 5 MB.");
        Directory.CreateDirectory(_root);
        var path = PhotoPath(server, productId);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(temporary, bytes);
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
        Changed?.Invoke(server.AbsoluteUri, productId);
    }

    private string PhotoPath(Uri server, string productId)
    {
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(server.AbsoluteUri.TrimEnd('/') + "\n" + (connection?.Active?.Id ?? "legacy") + "\n" + productId)));
        return Path.Combine(_root, key + ".photo");
    }

    private static string? Mime(byte[] bytes)
    {
        if (bytes.AsSpan().StartsWith(new byte[] { 0xff, 0xd8, 0xff })) return "image/jpeg";
        if (bytes.AsSpan().StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a })) return "image/png";
        if (bytes.Length >= 12 && Encoding.ASCII.GetString(bytes, 0, 4) == "RIFF" && Encoding.ASCII.GetString(bytes, 8, 4) == "WEBP") return "image/webp";
        return null;
    }
}
