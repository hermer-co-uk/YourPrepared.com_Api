namespace Prepper;
internal sealed record InvitationLink(Uri Server, string Token)
{
    public static bool TryParse(string? text, out InvitationLink? invitation)
    {
        invitation = null;
        if (string.IsNullOrWhiteSpace(text) || text.Length > 8192 || !Uri.TryCreate(text.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme != "yourprepared" || uri.Host != "join" || uri.AbsolutePath is not ("" or "/") || uri.Fragment.Length > 0) return false;
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var part in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = part.Split('=', 2);
            if (pair.Length != 2 || !values.TryAdd(Uri.UnescapeDataString(pair[0]), Uri.UnescapeDataString(pair[1]))) return false;
        }
        if (!values.TryGetValue("server", out var server) || !values.TryGetValue("token", out var token)
            || token.Length != 43 || token.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_'))
            || !Uri.TryCreate(server, UriKind.Absolute, out var address) || server.Length > 512
            || address.Scheme is not ("http" or "https") || address.UserInfo.Length > 0 || address.Query.Length > 0 || address.Fragment.Length > 0) return false;
        invitation = new(new Uri(address.AbsoluteUri.TrimEnd('/') + "/"), token);
        return true;
    }
}