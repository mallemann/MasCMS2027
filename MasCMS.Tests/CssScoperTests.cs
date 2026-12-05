using MasCMS.PageBuilder.Editor;

namespace MasCMS.Tests;

public class CssScoperTests
{
    private const string S = ".mpb-canvas";

    private static string Flat(string css) => string.Join(" ", css.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    [Fact]
    public void Root_html_und_body_werden_zum_Bereich()
    {
        var css = CssScoper.Scope(":root { --a: 1; } html { x: 1; } body { y: 2; } html body .x { z: 3; }", S);
        Assert.Contains(".mpb-canvas { --a: 1; }", Flat(css));
        Assert.Contains(".mpb-canvas { x: 1; }", Flat(css));
        Assert.Contains(".mpb-canvas { y: 2; }", Flat(css));
        Assert.Contains(".mpb-canvas .x { z: 3; }", Flat(css));
    }

    [Fact]
    public void Selektorlisten_werden_einzeln_beschraenkt()
    {
        var css = Flat(CssScoper.Scope(".a, h1.b > p, * { c: d; }", S));
        Assert.Contains(".mpb-canvas .a, .mpb-canvas h1.b > p, .mpb-canvas * { c: d; }", css);
    }

    [Fact]
    public void Kommas_in_Klammern_trennen_nicht()
    {
        var css = Flat(CssScoper.Scope(":is(.a, .b) .c { x: y; }", S));
        Assert.Contains(".mpb-canvas :is(.a, .b) .c { x: y; }", css);
    }

    [Fact]
    public void Media_wird_durchlaufen_keyframes_bleiben()
    {
        var css = Flat(CssScoper.Scope("@media (max-width: 760px) { .nav { a: b; } } @keyframes k { from { o: 0; } to { o: 1; } }", S));
        Assert.Contains("@media (max-width: 760px) { .mpb-canvas .nav { a: b; } }", css);
        Assert.Contains("@keyframes k { from { o: 0; } to { o: 1; } }", css);
    }

    [Fact]
    public void Kommentare_Strings_und_kaputtes_CSS()
    {
        var css = Flat(CssScoper.Scope("/* { kommentar } */ .q::before { content: \"{ ; }\"; } .offen { a: b", S));
        Assert.Contains(".mpb-canvas .q::before { content: \"{ ; }\"; }", css);
        Assert.DoesNotContain("kommentar", css);
        // Unvollständiger Block wirft nicht und landet im Bereich
        Assert.Contains(".mpb-canvas .offen", css);
    }

    [Fact]
    public void Css_eines_HTML_Blocks_gilt_nur_fuer_den_Block()
    {
        var css = Flat(CssScoper.Scope(":root { --x: 1; } .box, p { a: b; }", "#blk-b_0123456789ab"));
        Assert.Contains("#blk-b_0123456789ab { --x: 1; }", css);
        Assert.Contains("#blk-b_0123456789ab .box, #blk-b_0123456789ab p { a: b; }", css);
    }

    [Fact]
    public void Theme_Stylesheet_der_Website_laesst_sich_beschraenken()
    {
        var siteCss = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "wwwroot", "css", "site.css"));
        var css = CssScoper.Scope(siteCss, S);
        Assert.DoesNotContain("\n.btn ", "\n" + css);
        Assert.Contains(".mpb-canvas .block-heading", css);
        Assert.Contains(".mpb-canvas { --color-bg", Flat(css));
    }
}
