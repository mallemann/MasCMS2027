using MasCMS2027.Infrastructure;
using MasCMS2027.Models;
using MasCMS2027.Services;

namespace MasCMS.Tests;

public class SiteUrlsTests
{
    private static SiteConfig Site(string primary = "", string redirects = "") => new()
    {
        PrimaryUrl = primary,
        HomePageId = "p_home",
        Redirects = SiteUrls.ParseRedirects(redirects)
    };

    // ── Hauptadresse ─────────────────────────────────────────────────────────

    [Theory]
    [InlineData("", "")]
    [InlineData("  ", "")]
    [InlineData("https://www.Beispiel.ch", "https://www.beispiel.ch")]
    [InlineData("https://www.beispiel.ch/", "https://www.beispiel.ch")]
    [InlineData("www.beispiel.ch", "https://www.beispiel.ch")]
    [InlineData("http://localhost:5000", "http://localhost:5000")]
    [InlineData("https://masdrive.ch/mascms/", "https://masdrive.ch/mascms")]
    public void Hauptadresse_wird_normalisiert(string input, string expected) =>
        Assert.Equal(expected, SiteUrls.NormalizePrimaryUrl(input));

    [Theory]
    [InlineData("https://www.beispiel.ch/?a=1")]
    [InlineData("https://www.beispiel.ch/#x")]
    [InlineData("ftp://www.beispiel.ch")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://user:pw@beispiel.ch")]
    public void Hauptadresse_ungueltig(string input) =>
        Assert.Throws<CmsValidationException>(() => SiteUrls.NormalizePrimaryUrl(input));

    // ── Besucherstatistik ────────────────────────────────────────────────────

    [Theory]
    [InlineData("", "")]
    [InlineData("  https://statistik.beispiel.ch/tracker.js ", "https://statistik.beispiel.ch/tracker.js")]
    [InlineData("https://beispiel.ch/a/script.js?v=2", "https://beispiel.ch/a/script.js?v=2")]
    public void Tracker_Adresse_wird_normalisiert(string input, string expected) =>
        Assert.Equal(expected, SiteUrls.NormalizeTrackerScriptUrl(input));

    [Theory]
    [InlineData("http://beispiel.ch/tracker.js")]
    [InlineData("//beispiel.ch/tracker.js")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://beispiel.ch/t.js\" onload=\"alert(1)")]
    [InlineData("https://user:pw@beispiel.ch/t.js")]
    [InlineData("https://beispiel.ch/t.js#x")]
    public void Tracker_Adresse_ungueltig(string input) =>
        Assert.Throws<CmsValidationException>(() => SiteUrls.NormalizeTrackerScriptUrl(input));

    [Theory]
    [InlineData(" AB12CD34 ", "AB12CD34")]
    [InlineData("94db1cb1-74f4-4a40-ad6c-962362670409", "94db1cb1-74f4-4a40-ad6c-962362670409")]
    public void Tracker_Kennung_gueltig(string input, string expected) =>
        Assert.Equal(expected, SiteUrls.NormalizeTrackerSiteId(input));

    [Theory]
    [InlineData("AB12\"><script>")]
    [InlineData("AB 12")]
    [InlineData("ÄB12")]
    public void Tracker_Kennung_ungueltig(string input) =>
        Assert.Throws<CmsValidationException>(() => SiteUrls.NormalizeTrackerSiteId(input));

    [Fact]
    public void Tracker_nur_mit_Adresse_und_Kennung()
    {
        Assert.False(SiteUrls.HasTracker(new SiteConfig()));
        Assert.False(SiteUrls.HasTracker(new SiteConfig { TrackerScriptUrl = "https://beispiel.ch/t.js" }));
        Assert.False(SiteUrls.HasTracker(new SiteConfig { TrackerSiteId = "AB12CD34" }));
        Assert.True(SiteUrls.HasTracker(new SiteConfig { TrackerScriptUrl = "https://beispiel.ch/t.js", TrackerSiteId = "AB12CD34" }));
    }

    [Fact]
    public void BaseUrl_mit_und_ohne_Hauptadresse()
    {
        Assert.Equal("https://masdrive.ch/tb", SiteUrls.BaseUrl(Site(), "https", "masdrive.ch", "/tb"));
        Assert.Equal("https://www.beispiel.ch", SiteUrls.BaseUrl(Site("https://www.beispiel.ch"), "http", "localhost:5000", "/tb"));
        Assert.Equal("https://masdrive.ch/mascms", SiteUrls.BaseUrl(Site("https://masdrive.ch/mascms"), "https", "masdrive.ch", "/mascms"));
    }

    // ── Weiterleitungen: Liste ───────────────────────────────────────────────

    [Fact]
    public void Liste_lesen_mit_Kommentaren_und_Pfeil()
    {
        var list = SiteUrls.ParseRedirects("# Kommentar\n\n/Alt-Seite/   /neu\r\n/a/b/ -> https://example.ch/x\n");
        Assert.Equal(2, list.Count);
        Assert.Equal("/alt-seite", list[0].From);
        Assert.Equal("/neu", list[0].To);
        Assert.Equal("/a/b", list[1].From);
        Assert.Equal("https://example.ch/x", list[1].To);
    }

    [Theory]
    [InlineData("/nur-eine-spalte")]
    [InlineData("alt /neu")]
    [InlineData("//fremd /neu")]
    [InlineData("/alt?x=1 /neu")]
    [InlineData("/ /neu")]
    [InlineData("/alt javascript:alert(1)")]
    [InlineData("/alt //fremd.ch")]
    [InlineData("/alt /Alt/")]
    [InlineData("/a /x\n/A/ /y")]
    public void Liste_ungueltig(string text) =>
        Assert.Throws<CmsValidationException>(() => SiteUrls.ParseRedirects(text));

    [Fact]
    public void Liste_hin_und_zurueck()
    {
        var list = SiteUrls.ParseRedirects("/a /b\n/c/d /");
        Assert.Equal(2, SiteUrls.ParseRedirects(SiteUrls.FormatRedirects(list)).Count);
    }

    [Fact]
    public void Liste_mit_Kommentaren_wie_aus_einem_Import()
    {
        var text = "# Weiterleitungen alter WordPress-Adressen\n"
                 + "# Zeilen mit # werden ignoriert.\n"
                 + "\n"
                 + "/produkte/einkaufstaschen/ /einkaufstaschen\n";
        var list = SiteUrls.ParseRedirects(text);
        Assert.Contains(list, r => r.From == "/produkte/einkaufstaschen" && r.To == "/einkaufstaschen");
    }

    // ── Weiterleitungen: Auflösen ────────────────────────────────────────────

    [Theory]
    // keine Weiterleitung
    [InlineData("", "https", "masdrive.ch", "/tb", "/kontakt", "", null)]
    [InlineData("", "https", "masdrive.ch", "/tb", "/", "", null)]
    [InlineData("", "https", "masdrive.ch", "/tb", "", "", null)]
    // "/" am Ende, Abfrage bleibt
    [InlineData("", "https", "masdrive.ch", "/tb", "/kontakt/", "?a=1", "/tb/kontakt?a=1")]
    // Eintrag aus der Liste, mit und ohne "/" und Grossbuchstaben
    [InlineData("", "https", "masdrive.ch", "/tb", "/Alt/Seite/", "?x", "/tb/neu")]
    [InlineData("", "https", "masdrive.ch", "", "/alt/seite", "", "/neu")]
    [InlineData("", "https", "masdrive.ch", "", "/extern", "", "https://example.ch/x")]
    // fremder Host → Hauptadresse, in einem Schritt mit Liste bzw. "/"
    [InlineData("https://www.b.ch", "https", "b.ch", "", "/kontakt", "?a=1", "https://www.b.ch/kontakt?a=1")]
    [InlineData("https://www.b.ch", "http", "b.ch", "", "/kontakt/", "", "https://www.b.ch/kontakt")]
    [InlineData("https://www.b.ch", "https", "b.ch", "", "/alt/seite/", "", "https://www.b.ch/neu")]
    [InlineData("https://www.b.ch", "https", "b.ch", "", "/", "", "https://www.b.ch/")]
    // noch unter masdrive.ch/tb, Hauptadresse schon gesetzt: Unterpfad fällt weg
    [InlineData("https://www.b.ch", "https", "masdrive.ch", "/tb", "/kontakt", "", "https://www.b.ch/kontakt")]
    // Hauptadresse mit Unterpfad auf demselben Host: nichts; fremder Host: Pfad der Hauptadresse
    [InlineData("https://masdrive.ch/mascms", "https", "masdrive.ch", "/mascms", "/kontakt", "", null)]
    [InlineData("https://masdrive.ch/mascms", "https", "www.masdrive.ch", "/mascms", "/kontakt", "", "https://masdrive.ch/mascms/kontakt")]
    // richtiger Host (auch per http – das erledigt die https-Umleitung) → nichts
    [InlineData("https://www.b.ch", "https", "www.b.ch", "", "/kontakt", "", null)]
    [InlineData("https://www.b.ch", "http", "WWW.B.CH", "", "/kontakt", "", null)]
    // Verwaltung und localhost bleiben
    [InlineData("https://www.b.ch", "https", "masdrive.ch", "/tb", "/Admin/Einstellungen", "", null)]
    [InlineData("https://www.b.ch", "https", "masdrive.ch", "/tb", "/Account/Login", "?returnUrl=x", null)]
    [InlineData("https://www.b.ch", "https", "localhost:50925", "/tb", "/kontakt", "", null)]
    [InlineData("https://www.b.ch", "https", "127.0.0.1", "", "/kontakt", "", null)]
    [InlineData("https://www.b.ch", "https", "[::1]:5000", "", "/kontakt", "", null)]
    public void Aufloesen(string primary, string scheme, string host, string pathBase, string path, string query, string? expected)
    {
        var site = Site(primary, "/alt/seite /neu\n/extern https://example.ch/x");
        Assert.Equal(expected, SiteUrls.ResolveRedirect(site, scheme, host, pathBase, path, query));
    }

    // ── Sitemap und robots.txt ───────────────────────────────────────────────

    [Fact]
    public void Sitemap_nur_veroeffentlichte_oeffentliche_Seiten()
    {
        var site = Site();
        var pages = new List<CmsPage>
        {
            new() { Id = "p_home", Slug = "start", Status = "published", UpdatedAt = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc) },
            new() { Id = "p_a", Slug = "kontakt", Status = "published" },
            new() { Id = "p_b", Slug = "entwurf", Status = "draft" },
            new() { Id = "p_c", Slug = "intern", Status = "published", VisibilityRole = CmsRoles.Member }
        };
        var xml = SiteUrls.Sitemap("https://www.b.ch", site, pages);
        Assert.Contains("<loc>https://www.b.ch/</loc><lastmod>2026-12-01</lastmod>", xml);
        Assert.Contains("<loc>https://www.b.ch/kontakt</loc>", xml);
        Assert.DoesNotContain("start", xml);
        Assert.DoesNotContain("entwurf", xml);
        Assert.DoesNotContain("intern", xml);
        Assert.True(xml.IndexOf("https://www.b.ch/<", StringComparison.Ordinal) < xml.IndexOf("kontakt", StringComparison.Ordinal));
    }

    [Fact]
    public void Robots_gesperrt_und_frei()
    {
        Assert.Equal("User-agent: *\nDisallow: /\n", SiteUrls.Robots("https://www.b.ch", "", false));
        var frei = SiteUrls.Robots("https://masdrive.ch/tb", "/tb", true);
        Assert.Contains("Disallow: /tb/Admin\n", frei);
        Assert.Contains("Sitemap: https://masdrive.ch/tb/sitemap.xml\n", frei);
        Assert.DoesNotContain("Disallow: /\n", frei);
    }

    // ── Einstellungen speichern ──────────────────────────────────────────────

    [Fact]
    public async Task Neue_Website_ist_fuer_Suchmaschinen_gesperrt_und_Einstellungen_werden_geprueft()
    {
        using var cms = new TempCms();
        var svc = new SiteService(cms.Paths);
        var site = await svc.GetCopyAsync();
        Assert.False(site.AllowIndexing);

        site.PrimaryUrl = "www.Beispiel.ch/";
        site.Redirects = new() { new SiteRedirect { From = "/Alt/", To = "/neu" } };
        await svc.SaveAsync(site);
        var saved = await new SiteService(cms.Paths).GetAsync();
        Assert.Equal("https://www.beispiel.ch", saved.PrimaryUrl);
        Assert.Equal("/alt", saved.Redirects.Single().From);

        site.PrimaryUrl = "https://www.beispiel.ch/?seite=1";
        await Assert.ThrowsAsync<CmsValidationException>(() => svc.SaveAsync(site));
    }
}
