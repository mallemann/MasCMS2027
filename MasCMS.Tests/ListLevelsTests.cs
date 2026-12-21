using System.Text.Json.Nodes;
using MasCMS.PageBuilder.Core;

namespace MasCMS.Tests;

/// <summary>Block Liste: eingerückte Ebenen.</summary>
public class ListLevelsTests
{
    private static string[] Save(params string[] items)
    {
        using var cms = new TempCms();
        var blocks = cms.Tree.Normalize(new JsonArray(new JsonObject
        {
            ["type"] = "list",
            ["settings"] = new JsonObject { ["items"] = new JsonArray(items.Select(i => (JsonNode?)JsonValue.Create(i)).ToArray()) }
        }));
        return blocks.Single().Settings["items"]!.AsArray().Select(BlockTree.AsString).ToArray();
    }

    [Fact]
    public void Listen_ohne_Einrueckung_bleiben_gleich()
        => Assert.Equal(["Eins", "Zwei"], Save("Eins", "  Zwei ", "", "  "));

    [Fact]
    public void Ebenen_bleiben_erhalten()
        => Assert.Equal(["A", "\tB", "\t\tC", "\t\t\tD", "E"], Save("A", "\tB", "\t\tC", "\t\t\tD", "E"));

    [Fact]
    public void Ungueltige_Ebenen_werden_korrigiert()
    {
        // Erster Eintrag nie eingerückt, keine Ebene übersprungen (auch nach weggefallenen Leereinträgen), höchstens vier Ebenen
        Assert.Equal(["A", "\tB", "C"], Save("\t\tA", "\t\t\tB", "C"));
        Assert.Equal(["A", "\tB"], Save("A", "\t", "\t\tB"));
        Assert.Equal(["A", "\tB", "\t\tC", "\t\t\tD", "\t\t\tE"], Save("A", "\tB", "\t\tC", "\t\t\tD", "\t\t\t\tE"));
    }

    [Fact]
    public void Ausgabe_ist_verschachtelt()
    {
        var tree = ListLevels.Tree(new JsonArray("A", "\tB", "\t\tC", "\tD", "E"));
        Assert.Equal(["A", "E"], tree.Select(i => i.Text));
        Assert.Equal(["B", "D"], tree[0].Children.Select(i => i.Text));
        Assert.Equal("C", tree[0].Children[0].Children.Single().Text);
        Assert.Empty(tree[1].Children);
    }
}
