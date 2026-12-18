using MasCMS.PageBuilder.Core;
using MasCMS.PageBuilder.Model;
using MasCMS2027.Infrastructure;
using MasCMS2027.Models;
using MasCMS2027.Services;

namespace MasCMS.Tests;

public class SafeUrlTests
{
    [Theory]
    [InlineData("https://example.ch", "https://example.ch")]
    [InlineData("/kontakt", "/kontakt")]
    [InlineData("#anker", "#anker")]
    [InlineData("mailto:a@b.ch", "mailto:a@b.ch")]
    [InlineData("javascript:alert(1)", "")]
    [InlineData("data:text/html,x", "")]
    [InlineData("//fremd.example", "")]
    [InlineData("/\\fremd", "")]
    [InlineData("seite", "")]
    public void Clean(string input, string expected) => Assert.Equal(expected, SafeUrl.Clean(input));
}

public class SlugTests
{
    [Theory]
    [InlineData("Über uns", "ueber-uns")]
    [InlineData("  Café & Bäckerei  ", "cafe-baeckerei")]
    [InlineData("---", "seite")]
    public void From(string input, string expected) => Assert.Equal(expected, Slug.From(input));
}

public class PageServiceTests
{
    [Fact]
    public async Task Anlegen_Speichern_Konflikt_und_Wiederherstellen()
    {
        using var cms = new TempCms();
        var pages = new PageService(cms.Paths, cms.Tree);

        var page = await pages.CreateAsync("Über uns");
        Assert.Equal("ueber-uns", page.Slug);
        Assert.Equal("draft", page.Status);
        Assert.Equal(1, page.Revision);

        var second = await pages.CreateAsync("Über uns");
        Assert.Equal("ueber-uns-2", second.Slug);

        var blocks = cms.Tree.Normalize(new[] { new Block { Type = "spacer" } });
        var saved = await pages.SaveBlocksAsync(page.Id, 1, blocks);
        Assert.Equal(2, saved.Revision);
        Assert.Equal("spacer", saved.Blocks.Single().Type);

        // Veraltete Revision -> Konflikt statt stillem Überschreiben
        await Assert.ThrowsAsync<CmsConflictException>(() => pages.SaveBlocksAsync(page.Id, 1, blocks));

        var versions = await pages.GetVersionsAsync(page.Id);
        Assert.Contains(versions, v => v.Revision == 1);

        await pages.RestoreAsync(page.Id, 1);
        var restored = await pages.GetAsync(page.Id);
        Assert.Equal("heading", restored!.Blocks.Single().Type);
        Assert.Equal(3, restored.Revision);

        // Neu laden von der Platte
        var fresh = new PageService(cms.Paths, cms.Tree);
        Assert.Equal(2, (await fresh.GetAllAsync()).Count);
    }

    [Fact]
    public async Task Reservierte_und_doppelte_Kurznamen_werden_abgelehnt()
    {
        using var cms = new TempCms();
        var pages = new PageService(cms.Paths, cms.Tree);
        var a = await pages.CreateAsync("A");
        var b = await pages.CreateAsync("B");
        await Assert.ThrowsAsync<CmsValidationException>(() => pages.UpdateSettingsAsync(a.Id, "A", "admin", "", "published", "Public"));
        await Assert.ThrowsAsync<CmsValidationException>(() => pages.UpdateSettingsAsync(a.Id, "A", b.Slug, "", "published", "Public"));
        await Assert.ThrowsAsync<CmsValidationException>(() => pages.UpdateSettingsAsync(a.Id, "A", "Gross Klein", "", "published", "Public"));
    }

    [Fact]
    public async Task Loeschen_legt_Kopie_unter_backups_ab()
    {
        using var cms = new TempCms();
        var pages = new PageService(cms.Paths, cms.Tree);
        var a = await pages.CreateAsync("Weg damit");
        await pages.DeleteAsync(a.Id);
        Assert.Null(await pages.GetAsync(a.Id));
        Assert.Single(Directory.GetFiles(Path.Combine(cms.Paths.BackupsDir, "deleted")));
    }
}

public class PageAccessTests
{
    private static System.Security.Claims.ClaimsPrincipal User(params string[] roles)
    {
        var claims = roles.Select(r => new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role, r)).ToList();
        claims.Add(new(System.Security.Claims.ClaimTypes.Name, "x"));
        return new(new System.Security.Claims.ClaimsIdentity(claims, "test"));
    }

    [Fact]
    public void Sichtbarkeit_je_Rolle()
    {
        var anon = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity());
        var pub = new CmsPage { Status = "published", VisibilityRole = CmsRoles.Public };
        var members = new CmsPage { Status = "published", VisibilityRole = CmsRoles.Member };
        var draft = new CmsPage { Status = "draft" };

        Assert.True(PageAccess.IsVisible(pub, anon));
        Assert.False(PageAccess.IsVisible(members, anon));
        Assert.True(PageAccess.IsVisible(members, User(CmsRoles.Member)));
        Assert.False(PageAccess.IsVisible(members, User("Vorstand")));
        Assert.True(PageAccess.IsVisible(members, User(CmsRoles.Administrator)));
        Assert.False(PageAccess.IsVisible(draft, User(CmsRoles.Administrator)));
    }
}

public class MenuServiceTests
{
    [Fact]
    public async Task Hoechstens_drei_Ebenen_und_sichere_Adressen()
    {
        using var cms = new TempCms();
        var menus = new MenuService(cms.Paths);
        var menu = await menus.CreateAsync("Haupt");
        var json = """
            [{"label":"1","kind":"url","url":"javascript:x","children":[
              {"label":"2","kind":"page","pageId":"p_unbekannt0000","children":[
                {"label":"3","kind":"url","url":"/ok","children":[
                  {"label":"4","kind":"url","url":"/zu-tief"}]}]}]}]
            """;
        await menus.SaveAsync(menu.Id, "Haupt", json, new HashSet<string>());
        var saved = (await menus.GetAsync(menu.Id))!;
        var level1 = saved.Items.Single();
        Assert.Equal("", level1.Url);
        var level2 = level1.Children.Single();
        Assert.Equal("", level2.PageId);
        var level3 = level2.Children.Single();
        Assert.Equal("/ok", level3.Url);
        Assert.Empty(level3.Children);
    }
}

public class ThemeServiceTests
{
    [Fact]
    public void Mitgelieferte_Themes_und_Stylesheet()
    {
        using var cms = new TempCms();
        var themes = new ThemeService(cms.Paths);
        var all = themes.GetAll().Select(t => t.Id).ToList();
        Assert.Contains("klar", all);
        Assert.Contains("nord", all);
        Assert.Contains("editorial", all);
        Assert.Contains("labor", all);
        Assert.Contains("fabrik", all);

        // Jeder Wert eines mitgelieferten Themes besteht die Prüfung (sonst stünde ein Rückfallwert im CSS),
        // und seine Schriften stehen in der Auswahl des Editors.
        foreach (var t in themes.GetAll())
        {
            Assert.DoesNotContain("#222222", t.Values.Values);
            Assert.NotNull(ThemeService.FindFont(t.Values["font-body"]));
            Assert.NotNull(ThemeService.FindFont(t.Values["font-heading"]));
        }
        Assert.Contains("--color-accent: #2d68f5;", themes.Stylesheet("labor", ""));
        Assert.Contains("--color-accent: #24bd9f;", themes.Stylesheet("fabrik", ""));

        var css = themes.Stylesheet("nord", "body{}</style><script>");
        Assert.Contains("--color-bg: #0f1720;", css);
        Assert.DoesNotContain("</style", css);
    }

    [Theory]
    [InlineData("color-bg", "#ABCDEF", "#abcdef")]
    [InlineData("color-bg", "red;}body{", null)]
    [InlineData("font-size", "18px", "18px")]
    [InlineData("font-size", "18px;background:url(x)", null)]
    [InlineData("shadow", "soft", "soft")]
    [InlineData("shadow", "huge", null)]
    public void Werte_werden_geprueft(string key, string value, string? expected)
        => Assert.Equal(expected, ThemeService.Sanitize(key, value));

    [Fact]
    public async Task Eigenes_Theme_ableiten()
    {
        using var cms = new TempCms();
        var themes = new ThemeService(cms.Paths);
        var t = await themes.CreateAsync("Mein Theme", "klar", new Dictionary<string, string> { ["color-accent"] = "#ff0000", ["radius"] = "kaputt" }, "");
        Assert.Equal("mein-theme", t.Id);
        var values = themes.ResolvedValues(t.Id);
        Assert.Equal("#ff0000", values["color-accent"]);
        Assert.Equal("14px", values["radius"]); // ungültig -> Wert der Basis
    }
}

public class ImageTests
{
    [Fact]
    public void Demo_PNG_wird_erkannt()
    {
        var png = PngWriter.Workshop(64, 40);
        var info = ImageInfo.Detect(png);
        Assert.NotNull(info);
        Assert.Equal("image/png", info!.Mime);
        Assert.Equal(64, info.Width);
        Assert.Equal(40, info.Height);
    }

    [Fact]
    public void Kein_Bild_wird_abgelehnt()
    {
        Assert.Null(ImageInfo.Detect("<svg xmlns=\"http://www.w3.org/2000/svg\"></svg>"u8.ToArray()));
        Assert.Null(ImageInfo.Detect(new byte[4]));
    }

    [Fact]
    public async Task Upload_speichert_Datei_und_Eintrag()
    {
        using var cms = new TempCms();
        var media = new MediaService(cms.Paths);
        var item = await media.StoreAsync(PngWriter.Workshop(32, 20), "test<>.png");
        Assert.Matches(MediaService.FileNamePattern(), item.File);
        Assert.Equal("test.png", item.Name);
        Assert.True(File.Exists(media.PhysicalPath(item)));
        await Assert.ThrowsAsync<CmsValidationException>(() => media.StoreAsync("nope"u8.ToArray().Concat(new byte[20]).ToArray(), "x.png"));
    }
}

public class DemoContentTests
{
    [Fact]
    public async Task Beispielwebsite_wird_vollstaendig_angelegt()
    {
        using var cms = new TempCms();
        var pages = new PageService(cms.Paths, cms.Tree);
        var media = new MediaService(cms.Paths);
        var menus = new MenuService(cms.Paths);
        var layout = new LayoutService(cms.Paths);
        var site = new SiteService(cms.Paths);
        await new DemoContent(pages, media, menus, layout, site, cms.Tree).InstallAsync("Bergatelier");

        var all = await pages.GetAllAsync();
        Assert.Equal(5, all.Count);
        Assert.Equal("p_de0000000001", (await site.GetAsync()).HomePageId);
        Assert.Equal(5, (await media.GetAllAsync()).Count);
        Assert.Single((await menus.GetAllAsync()).Single().Items, i => i.Children.Count == 2);
        Assert.Equal("menu", (await layout.GetAsync()).Header.Single().Type);

        var home = all.Single(p => p.Id == "p_de0000000001");
        var mediaIds = BlockWalker.ReferencedIds(home.Blocks, cms.Registry, FieldKind.Media).ToList();
        Assert.Equal(5, mediaIds.Count); // Bild-Block + 4 Galeriebilder
        var row = home.Blocks.Single(b => b.Id == "b_de0000000060");
        Assert.Equal(4, row.Slots!.Count);
        Assert.Equal("[40,20,20,20]", row.Settings["widths"]!.ToJsonString());
    }
}
