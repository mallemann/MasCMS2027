using MasCMS.PageBuilder.Rendering;

namespace MasCMS.Tests;

public class HtmlLinksTests
{
    // Wie CmsRenderContext.ResolveUrl unter einem Unterpfad.
    private static string Tb(string href) => href.StartsWith('/') && !href.StartsWith("//") ? "/tb" + href : href;

    private static string R(string html) => HtmlLinks.Resolve(html, Tb);

    [Theory]
    [InlineData("<a href=\"/kontakt\">x</a>", "<a href=\"/tb/kontakt\">x</a>")]
    [InlineData("<a href=\"kontakt\">x</a>", "<a href=\"/tb/kontakt\">x</a>")]
    [InlineData("<a href=\"./kontakt\">x</a>", "<a href=\"/tb/kontakt\">x</a>")]
    [InlineData("<a href=\"./\">x</a>", "<a href=\"/tb/\">x</a>")]
    [InlineData("<a href=\"files/regeln.pdf\">x</a>", "<a href=\"/tb/files/regeln.pdf\">x</a>")]
    [InlineData("<img src=\"/media/m_0123456789ab.jpg\" alt=\"\">", "<img src=\"/tb/media/m_0123456789ab.jpg\" alt=\"\">")]
    public void Adressen_der_Website_bekommen_den_Unterpfad(string html, string expected)
        => Assert.Equal(expected, R(html));

    [Theory]
    [InlineData("<a href=\"https://example.ch/a\">x</a>")]
    [InlineData("<a href=\"mailto:info@example.ch\">x</a>")]
    [InlineData("<a href=\"tel:+41790000000\">x</a>")]
    [InlineData("<a href=\"//cdn.example.ch/x\">x</a>")]
    [InlineData("<a href=\"#anker\">x</a>")]
    [InlineData("<a href=\"?seite=2\">x</a>")]
    [InlineData("<a href=\"\">x</a>")]
    [InlineData("<a href=\"../oben\">x</a>")]
    [InlineData("<p class=\"href\">href=\"kontakt\" als Text</p>")]
    public void Andere_Adressen_und_Text_bleiben(string html)
        => Assert.Equal(html, R(html));

    [Fact]
    public void Ohne_Unterpfad_entsteht_eine_Adresse_ab_der_Wurzel()
        => Assert.Equal("<a href=\"/kontakt\">x</a>", HtmlLinks.Resolve("<a href=\"kontakt\">x</a>", h => h));

    [Fact]
    public void Mehrere_Links_und_Attribute()
    {
        var html = "<p><a href=\"kontakt\" target=\"_blank\" rel=\"noopener\">K</a> und <a href=\"https://x.ch\">X</a></p>";
        Assert.Equal("<p><a href=\"/tb/kontakt\" target=\"_blank\" rel=\"noopener\">K</a> und <a href=\"https://x.ch\">X</a></p>", R(html));
    }
}
