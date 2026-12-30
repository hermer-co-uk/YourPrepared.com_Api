using System.Globalization;
using MongoDB.Bson;

internal static class OpenFoodFactsImage
{
    private static readonly string[] Resolutions = ["400", "200", "100", "full"];

    public static string? FrontUrl(BsonDocument product, string barcode)
    {
        var significant = barcode.TrimStart('0');
        if (significant.Length is < 4 or > 40 || !significant.All(char.IsAsciiDigit))
        {
            return null;
        }

        var images = Document(product, "images");
        if (images is null)
        {
            return null;
        }

        var code = significant.PadLeft(13, '0');
        var folder = $"{code[..3]}/{code[3..6]}/{code[6..9]}/{code[9..]}";
        var selectedFront = Document(Document(images, "selected"), "front");
        var language = Text(product, "lang") ?? Text(product, "lc");
        var languages = new[] { "en", language }
            .Concat((selectedFront?.Names ?? []).Order(StringComparer.Ordinal))
            .Concat(images.Names.Where(name => name.StartsWith("front_", StringComparison.Ordinal))
                .Select(name => name[6..]).Order(StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal);

        foreach (var candidate in languages)
        {
            if (candidate is not { Length: 2 } || !candidate.All(char.IsAsciiLetterLower))
            {
                continue;
            }

            var key = $"front_{candidate}";
            var filename = Filename(Document(selectedFront, candidate), key)
                ?? Filename(Document(images, key), key);
            if (filename is not null)
            {
                return $"https://images.openfoodfacts.org/images/products/{folder}/{filename}";
            }
        }

        var legacyFilename = Filename(Document(images, "front"), "front");
        return legacyFilename is null ? null : $"https://images.openfoodfacts.org/images/products/{folder}/{legacyFilename}";
    }

    private static string? Filename(BsonDocument? image, string key)
    {
        if (image is null || !image.TryGetValue("rev", out var value)
            || !long.TryParse(value.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var revision)
            || revision <= 0)
        {
            return null;
        }

        var sizes = Document(image, "sizes");
        var resolution = sizes is null ? null : Resolutions.FirstOrDefault(sizes.Contains);
        return $"{key}.{revision.ToString(CultureInfo.InvariantCulture)}.{resolution ?? "400"}.jpg";
    }

    private static BsonDocument? Document(BsonDocument? node, string name) =>
        node is not null && node.TryGetValue(name, out var value) && value.IsBsonDocument
            ? value.AsBsonDocument : null;

    private static string? Text(BsonDocument node, string name) =>
        node.TryGetValue(name, out var value) && value.IsString ? value.AsString : null;
}
