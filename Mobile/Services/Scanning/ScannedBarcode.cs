namespace Prepper;

internal static class ScannedBarcode
{
    public static string? ReadProductCode(string? value, bool squareCode)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var text = value.Trim();
        var gtinStart = text switch
        {
            _ when text.StartsWith("(01)", StringComparison.Ordinal) => 4,
            _ when text.StartsWith("]d201", StringComparison.Ordinal)
                || text.StartsWith("]Q301", StringComparison.Ordinal)
                || text.StartsWith("]C101", StringComparison.Ordinal) => 5,
            _ when text.StartsWith("\u001d01", StringComparison.Ordinal) => 3,
            _ => -1
        };
        if (gtinStart >= 0)
        {
            return text.Length >= gtinStart + 14 ? FromGtin14(text.Substring(gtinStart, 14)) : null;
        }

        if (squareCode && Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
        {
            var path = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            var index = Array.IndexOf(path, "01");
            return index >= 0 && index + 1 < path.Length ? FromGtin14(path[index + 1]) : null;
        }

        if (squareCode && text.Length >= 16 && text.StartsWith("01", StringComparison.Ordinal)
            && FromGtin14(text.Substring(2, 14)) is { } gtin)
        {
            return gtin;
        }

        return text.All(char.IsAsciiDigit) ? text : null;
    }

    public static string? FromGtin14(string value)
    {
        if (value.Length != 14 || !value.All(char.IsAsciiDigit))
        {
            return null;
        }

        var sum = 0;
        for (var index = 0; index < value.Length; index++)
        {
            sum += (value[index] - '0') * (index % 2 == 0 ? 3 : 1);
        }

        if (sum == 0 || sum % 10 != 0)
        {
            return null;
        }

        // GS1 element strings and Digital Links pad shorter retail GTINs to 14 digits.
        return value.StartsWith("000000", StringComparison.Ordinal) ? value[6..]
            : value[0] == '0' ? value[1..] : value;
    }
}
