using System.Text;
using System.Text.RegularExpressions;

namespace MasCMS2027.Infrastructure;

/// <summary>Kurznamen für Adressen: Kleinbuchstaben, Ziffern, Bindestrich. Umlaute als ae/oe/ue.</summary>
public static partial class Slug
{
    /// <summary>Adressen, die das System selbst belegt.</summary>
    public static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "admin", "account", "setup", "status", "media", "theme.css", "css", "js", "lib", "img",
        "_content", "error", "index", "favicon.svg", "robots.txt",
        "site-icon.png", "apple-touch-icon.png", "site.webmanifest"
    };

    public static string From(string text)
    {
        var s = (text ?? "").Trim().ToLowerInvariant()
            .Replace("ä", "ae").Replace("ö", "oe").Replace("ü", "ue").Replace("ß", "ss");
        var normalized = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in normalized)
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark)
                continue;
            sb.Append(c);
        }
        var result = NonSlug().Replace(sb.ToString(), "-").Trim('-');
        result = MultiDash().Replace(result, "-");
        if (result.Length > 80) result = result[..80].Trim('-');
        return result.Length == 0 ? "seite" : result;
    }

    public static bool IsValid(string slug) => slug.Length is > 0 and <= 80 && Pattern().IsMatch(slug);

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonSlug();

    [GeneratedRegex("-{2,}")]
    private static partial Regex MultiDash();

    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$")]
    private static partial Regex Pattern();
}
