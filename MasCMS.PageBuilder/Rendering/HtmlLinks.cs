using System.Text.RegularExpressions;

namespace MasCMS.PageBuilder.Rendering;

/// <summary>
/// Löst Adressen im HTML eines Text-Blocks beim Ausgeben auf, wie <see cref="IBlockRenderContext.ResolveUrl"/>
/// es für Blockfelder tut. Gespeichert wird die Adresse ohne PathBase.
/// <list type="bullet">
/// <item><c>/kontakt</c> → PathBase + <c>/kontakt</c></item>
/// <item><c>kontakt</c>, <c>./kontakt</c>, <c>files/x.pdf</c> → wie <c>/kontakt</c> usw. Seiten liegen alle auf einer Ebene,
/// eine relative Adresse ist also immer von der Website-Wurzel aus gemeint. Ohne diese Regel hängt das Ziel davon ab,
/// ob die aktuelle Adresse mit «/» endet (<c>/tb</c> → <c>/kontakt</c>, <c>/tb/</c> → <c>/tb/kontakt</c>).</item>
/// <item><c>./</c> → Startseite</item>
/// <item>Unverändert: mit Schema (<c>https:</c>, <c>mailto:</c> …), <c>//host</c>, <c>#anker</c>, <c>?abfrage</c>, leer, <c>../</c>.</item>
/// </list>
/// Betrifft <c>href</c> und <c>src</c>. Das HTML ist vom Sanitizer serialisiert, Attribute stehen also in doppelten Anführungszeichen.
/// </summary>
public static partial class HtmlLinks
{
    public static string Resolve(string html, Func<string, string> resolveUrl)
    {
        if (string.IsNullOrEmpty(html)) return html ?? "";
        return LinkAttr().Replace(html, m =>
        {
            var value = m.Groups["v"].Value;
            var resolved = ResolveOne(value, resolveUrl);
            return ReferenceEquals(resolved, value) ? m.Value : m.Groups["pre"].Value + resolved + "\"";
        });
    }

    internal static string ResolveOne(string value, Func<string, string> resolveUrl)
    {
        var v = value.Trim();
        if (v.Length == 0 || v[0] is '#' or '?' || v.StartsWith("//") || v.StartsWith("../") || Scheme().IsMatch(v))
            return value;
        if (v[0] == '/') return resolveUrl(v);
        if (v.StartsWith("./")) v = v[2..];
        return resolveUrl("/" + v);
    }

    [GeneratedRegex("(?<pre>\\s(?:href|src)\\s*=\\s*\")(?<v>[^\"]*)\"", RegexOptions.IgnoreCase)]
    private static partial Regex LinkAttr();

    [GeneratedRegex("^[a-zA-Z][a-zA-Z0-9+.\\-]*:")]
    private static partial Regex Scheme();
}
