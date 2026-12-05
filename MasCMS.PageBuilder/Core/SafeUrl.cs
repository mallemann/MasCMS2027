namespace MasCMS.PageBuilder.Core;

/// <summary>
/// Erlaubt nur http(s), mailto, tel, Pfade ab "/" und Sprungmarken "#…".
/// Alles andere (javascript:, data:, //fremd.host) wird zu einer leeren Zeichenkette.
/// </summary>
public static class SafeUrl
{
    public static string Clean(string? url)
    {
        url = (url ?? "").Trim();
        if (url.Length == 0 || url.Length > 2000) return "";
        if (url.Any(c => c < 0x20 || c == 0x7F)) return "";

        if (url.StartsWith("http:", StringComparison.OrdinalIgnoreCase) ||
            url.StartsWith("https:", StringComparison.OrdinalIgnoreCase) ||
            url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ||
            url.StartsWith("tel:", StringComparison.OrdinalIgnoreCase))
            return url;

        if (url.StartsWith('/') && !url.StartsWith("//") && !url.StartsWith("/\\"))
            return url;

        if (url.StartsWith('#') && !url.Contains(' '))
            return url;

        return "";
    }
}
