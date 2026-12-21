using System.Text.Json.Nodes;
using MasCMS.PageBuilder.Core;

namespace MasCMS.Tests;

/// <summary>Block Tabelle: Auswahl der Rahmen.</summary>
public class TableBordersTests
{
    [Theory]
    [InlineData("""{ "rows": [["a"]] }""", "rows")] // bestehende Tabellen ohne Angabe
    [InlineData("""{ "rows": [["a"]], "borders": "outer" }""", "outer")]
    [InlineData("""{ "rows": [["a"]], "borders": "x\" onclick=" }""", "rows")]
    public void Rahmen_nur_aus_der_Auswahl(string settings, string expected)
    {
        using var cms = new TempCms();
        var blocks = cms.Tree.Normalize(new JsonArray(new JsonObject { ["type"] = "table", ["settings"] = JsonNode.Parse(settings) }));
        Assert.Equal(expected, BlockTree.AsString(blocks.Single().Settings["borders"]));
    }
}
