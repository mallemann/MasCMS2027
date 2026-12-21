using System.Text.Json.Nodes;
using MasCMS.PageBuilder.Core;

namespace MasCMS.Tests;

/// <summary>Block Abstand: Stärke der Trennlinie.</summary>
public class SpacerTests
{
    [Theory]
    [InlineData("""{ "line": true }""", "1")] // bestehende Blöcke ohne Angabe
    [InlineData("""{ "line": true, "lineWidth": "4" }""", "4")]
    [InlineData("""{ "line": true, "lineWidth": "4px;color:red" }""", "1")]
    public void Linienstaerke_nur_aus_der_Auswahl(string settings, string expected)
    {
        using var cms = new TempCms();
        var blocks = cms.Tree.Normalize(new JsonArray(new JsonObject { ["type"] = "spacer", ["settings"] = JsonNode.Parse(settings) }));
        Assert.Equal(expected, BlockTree.AsString(blocks.Single().Settings["lineWidth"]));
    }
}
