using System.Text.Json.Nodes;
using MasCMS2027.Infrastructure;
using MasCMS2027.Services;

namespace MasCMS.Tests;

/// <summary>Website-Icon: Prüfung beim Hochladen, Ablage, Manifest.</summary>
public class SiteIconTests
{
    private static byte[] Png(int w, int h) => PngWriter.Encode(w, h, (_, _) => (20, 140, 200));

    [Fact]
    public void Quadratisches_PNG_wird_angenommen()
    {
        Assert.Equal(512, SiteIconService.Validate(Png(512, 512)));
        Assert.Equal(180, SiteIconService.Validate(Png(180, 180)));
    }

    [Theory]
    [InlineData(512, 400, "quadratisch")]
    [InlineData(100, 100, "zwischen")]
    [InlineData(4096, 4096, "zwischen")]
    public void Falsche_Masse_werden_abgelehnt(int w, int h, string text)
    {
        var ex = Assert.Throws<CmsValidationException>(() => SiteIconService.Validate(Png(w, h)));
        Assert.Contains(text, ex.Message);
    }

    [Fact]
    public void Nur_PNG_ist_erlaubt()
    {
        var gif = "GIF89a"u8.ToArray().Concat(new byte[] { 0, 2, 0, 2 }).Concat(new byte[30]).ToArray();
        var ex = Assert.Throws<CmsValidationException>(() => SiteIconService.Validate(gif));
        Assert.Contains("PNG", ex.Message);
        Assert.Throws<CmsValidationException>(() => SiteIconService.Validate("<svg></svg>"u8.ToArray()));
    }

    [Fact]
    public async Task Speichern_Groesse_und_Entfernen()
    {
        using var cms = new TempCms();
        var icon = new SiteIconService(cms.Paths);
        Assert.False(icon.Exists);
        Assert.Equal("", icon.Version);
        Assert.Equal(0, icon.Size);

        await icon.SaveAsync(Png(256, 256));
        Assert.True(icon.Exists);
        Assert.Equal(256, icon.Size);
        Assert.NotEqual("", icon.Version);
        Assert.Equal(Path.Combine(cms.Paths.DataDir, "site-icon.png"), icon.FilePath);

        await Assert.ThrowsAsync<CmsValidationException>(() => icon.SaveAsync(Png(300, 200)));
        Assert.Equal(256, icon.Size); // ungültiges Bild ersetzt das alte nicht

        icon.Delete();
        Assert.False(icon.Exists);
    }

    [Fact]
    public void Manifest_mit_relativen_Adressen()
    {
        var json = JsonNode.Parse(SiteIconService.Manifest("Bergatelier Zürich", 512, "abc"))!;
        Assert.Equal("Bergatelier Zürich", (string?)json["name"]);
        Assert.Equal("./", (string?)json["start_url"]);
        Assert.Equal("browser", (string?)json["display"]);
        var icon = json["icons"]![0]!;
        Assert.Equal("site-icon.png?v=abc", (string?)icon["src"]);
        Assert.Equal("512x512", (string?)icon["sizes"]);
        Assert.Equal("image/png", (string?)icon["type"]);
    }

    [Theory]
    [InlineData("site-icon.png")]
    [InlineData("apple-touch-icon.png")]
    [InlineData("site.webmanifest")]
    public void Icon_Adressen_sind_reserviert(string slug) => Assert.Contains(slug, Slug.Reserved);
}
