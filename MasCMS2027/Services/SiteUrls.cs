using System.Globalization;
using System.Net;
using System.Security;
using System.Text;
using MasCMS2027.Infrastructure;
using MasCMS2027.Models;

namespace MasCMS2027.Services;

/// <summary>
/// Adressen der Website: Hauptadresse, Weiterleitungen, Sitemap, robots.txt und canonical.
/// Reine Funktionen ohne HttpContext, damit sie sich direkt testen lassen.
/// </summary>
public static class SiteUrls
{
    public const int MaxRedirects = 500;

    /// <summary>Bereiche, die nie auf die Hauptadresse umgeleitet werden (Verwaltung bleibt unter jeder Adresse erreichbar).</summary>
    private static readonly string[] HostRedirectExempt = { "/Admin", "/Account", "/Setup", "/Status" };

    // ── Hauptadresse ─────────────────────────────────────────────────────────

    /// <summary>
    /// "" oder die Adresse der Startseite: "https://host[:port]" bzw. mit Unterpfad "https://host/pfad"
    /// (ohne / am Ende, ohne ?…). Wirft bei ungültiger Eingabe.
    /// </summary>
    public static string NormalizePrimaryUrl(string? input)
    {
        var s = (input ?? "").Trim();
        if (s.Length == 0) return "";
        if (!s.Contains("://")) s = "https://" + s;
        if (!Uri.TryCreate(s, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) ||
            string.IsNullOrEmpty(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo))
            throw new CmsValidationException("Die Hauptadresse muss eine Web-Adresse sein, z.B. https://www.beispiel.ch");
        if (uri.Query.Length > 0 || uri.Fragment.Length > 0 || s.EndsWith('?') || s.EndsWith('#'))
            throw new CmsValidationException("Die Hauptadresse ist die Adresse der Startseite, ohne ? oder # (z.B. https://www.beispiel.ch).");
        return uri.GetLeftPart(UriPartial.Authority).ToLowerInvariant() + uri.AbsolutePath.TrimEnd('/');
    }

    // ── Besucherstatistik ────────────────────────────────────────────────────

    /// <summary>"" oder die https-Adresse des Tracker-Skripts (ohne #). Wirft bei ungültiger Eingabe.</summary>
    public static string NormalizeTrackerScriptUrl(string? input)
    {
        var s = (input ?? "").Trim();
        if (s.Length == 0) return "";
        if (s.Length > 300 ||
            !Uri.TryCreate(s, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            string.IsNullOrEmpty(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo) || uri.Fragment.Length > 0 ||
            s.Any(c => char.IsWhiteSpace(c) || c is '"' or '\'' or '<' or '>'))
            throw new CmsValidationException("Die Tracker-Adresse muss mit https:// beginnen, z.B. https://statistik.beispiel.ch/tracker.js");
        return uri.AbsoluteUri;
    }

    /// <summary>"" oder die Kennung der Website beim Statistikdienst: Buchstaben, Ziffern und -, höchstens 64 Zeichen.</summary>
    public static string NormalizeTrackerSiteId(string? input)
    {
        var s = (input ?? "").Trim();
        if (s.Length == 0) return "";
        if (s.Length > 64 || !s.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'))
            throw new CmsValidationException("Die Website-Kennung darf nur Buchstaben, Ziffern und - enthalten (höchstens 64 Zeichen).");
        return s;
    }

    /// <summary>Tracker einbinden? Nur wenn Adresse und Kennung gesetzt sind.</summary>
    public static bool HasTracker(SiteConfig site) =>
        site.TrackerScriptUrl.Length > 0 && site.TrackerSiteId.Length > 0;

    /// <summary>Basisadresse für absolute Links (ohne / am Ende): die Hauptadresse, sonst Adresse der Anfrage mit Unterpfad.</summary>
    public static string BaseUrl(SiteConfig site, string scheme, string host, string pathBase) =>
        site.PrimaryUrl.Length > 0 ? site.PrimaryUrl : scheme + "://" + host + pathBase.TrimEnd('/');

    // ── Weiterleitungen ──────────────────────────────────────────────────────

    /// <summary>Vergleichsform eines Pfads: Kleinbuchstaben, ohne / am Ende (ausser "/").</summary>
    public static string NormalizePath(string path)
    {
        var p = (path ?? "").Trim();
        if (p.Length == 0) return "/";
        if (!p.StartsWith('/')) p = "/" + p;
        p = p.TrimEnd('/');
        return p.Length == 0 ? "/" : p.ToLowerInvariant();
    }

    /// <summary>
    /// Eine Zeile je Weiterleitung: "/alt  /neu" (Leerzeichen, Tab oder "->" dazwischen).
    /// Leere Zeilen und Zeilen mit # am Anfang werden übersprungen. Wirft mit Zeilennummer bei Fehlern.
    /// </summary>
    public static List<SiteRedirect> ParseRedirects(string? text)
    {
        var result = new List<SiteRedirect>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var lines = (text ?? "").Replace("\r\n", "\n").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var parts = line.Replace("->", " ").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2)
                throw new CmsValidationException($"Weiterleitungen, Zeile {i + 1}: erwartet «/alte-adresse /neue-adresse».");
            var from = CleanFrom(parts[0], i + 1);
            var to = CleanTo(parts[1], i + 1);
            if (!seen.Add(from))
                throw new CmsValidationException($"Weiterleitungen, Zeile {i + 1}: «{from}» kommt doppelt vor.");
            if (!to.Contains("://") && NormalizePath(to) == from)
                throw new CmsValidationException($"Weiterleitungen, Zeile {i + 1}: Ziel und Quelle sind gleich.");
            result.Add(new SiteRedirect { From = from, To = to });
        }
        if (result.Count > MaxRedirects)
            throw new CmsValidationException($"Höchstens {MaxRedirects} Weiterleitungen.");
        return result;
    }

    public static string FormatRedirects(IEnumerable<SiteRedirect> redirects)
    {
        var list = redirects.ToList();
        if (list.Count == 0) return "";
        var width = Math.Min(60, list.Max(r => r.From.Length)) + 2;
        return string.Join("\n", list.Select(r => r.From.PadRight(width) + r.To));
    }

    private static string CleanFrom(string s, int line)
    {
        if (!s.StartsWith('/') || s.StartsWith("//") || s.Contains('\\') || s.Contains('?') || s.Contains('#'))
            throw new CmsValidationException($"Weiterleitungen, Zeile {line}: die alte Adresse ist ein Pfad wie /alte-seite/ (ohne Domain und ohne ?).");
        var n = NormalizePath(s);
        if (n == "/")
            throw new CmsValidationException($"Weiterleitungen, Zeile {line}: die Startseite «/» lässt sich nicht umleiten.");
        return n;
    }

    private static string CleanTo(string s, int line)
    {
        if (s.StartsWith('/') && !s.StartsWith("//") && !s.Contains('\\')) return s;
        if (Uri.TryCreate(s, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) && string.IsNullOrEmpty(uri.UserInfo))
            return s;
        throw new CmsValidationException($"Weiterleitungen, Zeile {line}: das Ziel ist ein Pfad wie /neue-seite oder eine Adresse mit https://.");
    }

    /// <summary>
    /// Ziel einer permanenten Weiterleitung oder null. Reihenfolge: Eintrag aus der Liste,
    /// sonst / am Ende entfernen; dazu fremder Host → Hauptadresse. Alles in einem Schritt.
    /// </summary>
    public static string? ResolveRedirect(SiteConfig site, string scheme, string host, string pathBase, string path, string query)
    {
        var p = string.IsNullOrEmpty(path) ? "/" : path;
        var exempt = HostRedirectExempt.Any(x => p.StartsWith(x + "/", StringComparison.OrdinalIgnoreCase) ||
                                                 p.Equals(x, StringComparison.OrdinalIgnoreCase));

        string? newPath = null;
        string? absolute = null;

        var key = NormalizePath(p);
        var rule = site.Redirects.FirstOrDefault(r => r.From == key);
        if (rule != null && !exempt)
        {
            if (rule.To.Contains("://")) absolute = rule.To;
            else newPath = rule.To;
        }
        else if (p.Length > 1 && p.EndsWith('/'))
        {
            newPath = p.TrimEnd('/');
            if (newPath.Length == 0) newPath = "/";
        }

        if (absolute != null) return absolute;

        var wrongHost = site.PrimaryUrl.Length > 0 && !exempt && !IsLoopback(host) &&
                        !string.Equals(HostOf(site.PrimaryUrl), host, StringComparison.OrdinalIgnoreCase);

        if (newPath == null && !wrongHost) return null;

        // Auf die Hauptadresse: deren Pfad ersetzt den Unterpfad der Anfrage (masdrive.ch/tb/x → www.b.ch/x).
        var rest = (newPath ?? p) + (newPath != null && rule != null ? "" : query);
        return wrongHost ? site.PrimaryUrl + rest : pathBase + rest;
    }

    private static string HostOf(string primaryUrl)
    {
        var h = primaryUrl[(primaryUrl.IndexOf("://", StringComparison.Ordinal) + 3)..];
        var slash = h.IndexOf('/');
        return slash < 0 ? h : h[..slash];
    }

    private static bool IsLoopback(string host)
    {
        var h = host;
        if (h.StartsWith('['))
        {
            var end = h.IndexOf(']');
            h = end > 0 ? h[1..end] : h;
        }
        else if (h.Count(c => c == ':') == 1) h = h[..h.IndexOf(':')];
        if (h.Equals("localhost", StringComparison.OrdinalIgnoreCase)) return true;
        return IPAddress.TryParse(h, out var ip) && IPAddress.IsLoopback(ip);
    }

    // ── Sitemap, robots.txt, canonical ───────────────────────────────────────

    /// <summary>Seiten, die in die Sitemap gehören: veröffentlicht und öffentlich.</summary>
    public static IEnumerable<CmsPage> IndexablePages(IEnumerable<CmsPage> pages) =>
        pages.Where(p => p.IsPublished && p.VisibilityRole == CmsRoles.Public);

    public static string PageUrl(string baseUrl, SiteConfig site, CmsPage page) =>
        page.Id == site.HomePageId ? baseUrl + "/" : baseUrl + "/" + page.Slug;

    public static string Sitemap(string baseUrl, SiteConfig site, IEnumerable<CmsPage> pages)
    {
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
        sb.Append("<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">\n");
        foreach (var p in IndexablePages(pages).OrderBy(p => p.Id == site.HomePageId ? 0 : 1).ThenBy(p => p.Slug, StringComparer.Ordinal))
        {
            sb.Append("  <url><loc>").Append(SecurityElement.Escape(PageUrl(baseUrl, site, p))).Append("</loc>")
              .Append("<lastmod>").Append(p.UpdatedAt.ToUniversalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append("</lastmod></url>\n");
        }
        sb.Append("</urlset>\n");
        return sb.ToString();
    }

    public static string Robots(string baseUrl, string pathBase, bool allowIndexing)
    {
        if (!allowIndexing) return "User-agent: *\nDisallow: /\n";
        var pb = pathBase.TrimEnd('/');
        return "User-agent: *\n" +
               $"Disallow: {pb}/Admin\n" +
               $"Disallow: {pb}/Account\n" +
               $"Disallow: {pb}/Setup\n" +
               "\n" +
               $"Sitemap: {baseUrl}/sitemap.xml\n";
    }
}
