using System.Text.Json.Nodes;
using MasCMS.PageBuilder.Core;
using MasCMS.PageBuilder.Editor;
using MasCMS.PageBuilder.Model;
using MasCMS2027.Infrastructure;
using MasCMS2027.Models;
using MasCMS2027.Services;

namespace MasCMS.Tests;

/// <summary>PDF und MP4 in der Medienverwaltung, Video-Block, Verwendung über Links.</summary>
public class MediaFileTests
{
    private static byte[] Pdf => "%PDF-1.7\n%âãÏÓ\n1 0 obj\n<<>>\nendobj\n"u8.ToArray();

    // MP4: Box-Grösse, "ftyp", Marke "isom", dann Füllbytes
    private static byte[] Mp4 => new byte[] { 0, 0, 0, 0x20 }.Concat("ftypisom"u8.ToArray()).Concat(new byte[40]).ToArray();

    [Fact]
    public void Dateien_werden_am_Inhalt_erkannt()
    {
        Assert.Equal("application/pdf", MediaService.DetectFile(Pdf)?.Mime);
        Assert.Equal("video/mp4", MediaService.DetectFile(Mp4)?.Mime);
        Assert.Null(MediaService.DetectFile("<html><script>x</script></html>"u8));
        // ftyp mit fremder Marke (z.B. HEIC-Bild) ist kein MP4
        Assert.Null(MediaService.DetectFile(new byte[] { 0, 0, 0, 0x18 }.Concat("ftypheic"u8.ToArray()).Concat(new byte[20]).ToArray()));
    }

    [Theory]
    [InlineData("m_0123456789ab.pdf", true)]
    [InlineData("m_0123456789ab.mp4", true)]
    [InlineData("m_0123456789ab.exe", false)]
    [InlineData("m_0123456789ab.svg", false)]
    public void Erlaubte_Dateinamen(string file, bool ok) => Assert.Equal(ok, MediaService.FileNamePattern().IsMatch(file));

    [Fact]
    public async Task PDF_und_Video_werden_gespeichert()
    {
        using var cms = new TempCms();
        var media = new MediaService(cms.Paths);
        var pdf = await media.StoreAsync(Pdf, "Turnierregeln.pdf");
        var mp4 = await media.StoreAsync(Mp4, "clip.mp4");
        Assert.EndsWith(".pdf", pdf.File);
        Assert.Equal("file", pdf.Kind);
        Assert.Equal("video", mp4.Kind);
        Assert.False(mp4.IsImage);
        Assert.True(File.Exists(media.PhysicalPath(mp4)));

        // Abgeleitete Eigenschaften landen nicht in media.json
        var json = await File.ReadAllTextAsync(cms.Paths.File("media.json"));
        Assert.DoesNotContain("isImage", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Link_auf_ein_PDF_zaehlt_als_Verwendung()
    {
        using var cms = new TempCms();
        var item = new MediaItem { Id = "m_0123456789ab", File = "m_0123456789ab.pdf", Mime = "application/pdf" };
        var mit = new List<Block> { Block("text", new JsonObject { ["html"] = "<p><a href=\"/media/m_0123456789ab.pdf\">Regeln</a></p>" }) };
        var ohne = new List<Block> { Block("text", new JsonObject { ["html"] = "<p>Nichts</p>" }) };
        Assert.True(MediaUsage.Uses(mit, item, cms.Registry));
        Assert.False(MediaUsage.Uses(ohne, item, cms.Registry));

        var menus = new List<Menu> { new() { Id = "n_1", Name = "Haupt", Items = { new MenuItem { Kind = "url", Url = "/media/m_0123456789ab.pdf" } } } };
        Assert.True(MediaUsage.LinkedFromMenus(menus, item));
    }

    [Fact]
    public void Video_Block_zaehlt_als_Medium_und_wird_geprueft()
    {
        using var cms = new TempCms();
        var blocks = cms.Tree.Normalize(JsonNode.Parse("""
            [{ "id": "b_1", "type": "video", "settings": { "mediaId": "m_aaaaaaaaaaaa", "posterId": "m_bbbbbbbbbbbb", "width": "riesig", "caption": "Film" } }]
            """));
        var settings = blocks.Single().Settings;
        Assert.Equal("medium", BlockTree.AsString(settings["width"]));
        var ids = BlockWalker.ReferencedIds(blocks, cms.Registry, FieldKind.Media).ToList();
        Assert.Contains("m_aaaaaaaaaaaa", ids);
        Assert.Contains("m_bbbbbbbbbbbb", ids);
    }

    [Fact]
    public void Editor_zeigt_Bilder_und_Videos_getrennt()
    {
        using var cms = new TempCms();
        var json = new EditorConfigBuilder(cms.Registry).Build(new List<Block>(), 1, "/s", "/p",
            new List<EditorMediaOption>
            {
                new("m_img000000001", "Bild", "/media/m_img000000001.png", "image"),
                new("m_vid000000001", "Film", "/media/m_vid000000001.mp4", "video"),
                new("m_pdf000000001", "Regeln", "/media/m_pdf000000001.pdf", "file")
            },
            new List<EditorMenuOption>());
        var cfg = JsonNode.Parse(json)!;
        Assert.Single(cfg["media"]!.AsArray());
        Assert.Equal("m_vid000000001", cfg["videos"]![0]!["id"]!.GetValue<string>());
        var video = cfg["types"]!.AsArray().Single(t => t!["id"]!.GetValue<string>() == "video")!;
        var videoField = video["fields"]!.AsArray().Single(f => f!["name"]!.GetValue<string>() == "mediaId")!;
        Assert.Single(videoField["options"]!.AsArray());
        Assert.DoesNotContain("m_pdf000000001", cfg["types"]!.ToJsonString());
    }

    private static Block Block(string type, JsonObject settings) => new() { Id = "b_" + Guid.NewGuid().ToString("N")[..8], Type = type, Settings = settings };
}
