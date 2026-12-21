using System.Text.Json.Nodes;
using MasCMS.PageBuilder.Core;

namespace MasCMS.Tests;

/// <summary>Video-Block mit Link auf YouTube oder Vimeo.</summary>
public class VideoEmbedTests
{
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "https://www.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/watch?list=PLx&v=dQw4w9WgXcQ&t=1m30s", "https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=90")]
    [InlineData("youtu.be/dQw4w9WgXcQ?si=abc&t=42", "https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=42")]
    [InlineData("https://m.youtube.com/shorts/dQw4w9WgXcQ", "https://www.youtube.com/shorts/dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/live/dQw4w9WgXcQ", "https://www.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("<iframe width=\"560\" src=\"https://www.youtube.com/embed/dQw4w9WgXcQ?si=x&amp;start=10\" allowfullscreen></iframe>", "https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=10")]
    [InlineData("https://vimeo.com/76979871", "https://vimeo.com/76979871")]
    [InlineData("https://vimeo.com/76979871/abcdef1234#t=1m5s", "https://vimeo.com/76979871/abcdef1234#t=65s")]
    [InlineData("https://player.vimeo.com/video/76979871?h=abcdef1234", "https://vimeo.com/76979871/abcdef1234")]
    [InlineData("https://vimeo.com/channels/staffpicks/76979871", "https://vimeo.com/76979871")]
    public void Links_werden_erkannt(string input, string expected)
    {
        var embed = VideoEmbed.Parse(input);
        Assert.Equal(expected, embed?.PageUrl);
        // Die gespeicherte Adresse führt wieder zum selben Video.
        Assert.Equal(embed, VideoEmbed.Parse(expected));
    }

    [Theory]
    [InlineData("")]
    [InlineData("https://example.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://youtube.com.example.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/watch?v=zukurz")]
    [InlineData("https://www.youtube.com/@kanal")]
    [InlineData("https://www.youtube.com/embed/\"onload=alert(1)")]
    [InlineData("javascript://youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("<iframe></iframe>")]
    public void Anderes_wird_nicht_eingebettet(string input) => Assert.Null(VideoEmbed.Parse(input));

    [Fact]
    public void Player_Adresse_ist_datensparsam()
    {
        Assert.Equal("https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ?rel=0&start=5&loop=1&playlist=dQw4w9WgXcQ",
            VideoEmbed.Parse("https://youtu.be/dQw4w9WgXcQ?t=5")!.PlayerUrl(loop: true));
        Assert.Equal("https://player.vimeo.com/video/76979871?h=abcdef1234&dnt=1",
            VideoEmbed.Parse("https://vimeo.com/76979871/abcdef1234")!.PlayerUrl(loop: false));
    }

    [Fact]
    public void Block_speichert_den_Link_einheitlich()
    {
        using var cms = new TempCms();
        string Url(string url) => BlockTree.AsString(cms.Tree.Normalize(new JsonArray(new JsonObject
        {
            ["id"] = "b_1", ["type"] = "video", ["settings"] = new JsonObject { ["url"] = url }
        })).Single().Settings["url"]);

        Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", Url(" youtu.be/dQw4w9WgXcQ?si=abc "));
        // Unbekannte Adresse bleibt stehen (der Editor meldet sie), wird aber nicht ausgegeben; Gefährliches fällt weg.
        Assert.Equal("https://example.com/film", Url("https://example.com/film"));
        Assert.Equal("", Url("javascript:alert(1)"));
    }

    [Fact]
    public void Bestehender_Video_Block_ohne_Link_bleibt_gueltig()
    {
        using var cms = new TempCms();
        var settings = cms.Tree.Normalize(JsonNode.Parse("""
            [{ "id": "b_1", "type": "video", "settings": { "mediaId": "m_aaaaaaaaaaaa" } }]
            """)).Single().Settings;
        Assert.Equal("m_aaaaaaaaaaaa", BlockTree.AsString(settings["mediaId"]));
        Assert.Equal("", BlockTree.AsString(settings["url"]));
    }
}
