using System.Text.Json.Nodes;
using MasCMS.PageBuilder.Core;

namespace MasCMS.Tests;

public class BlockTreeTests
{
    private static List<MasCMS.PageBuilder.Model.Block> Normalize(string json)
    {
        using var cms = new TempCms();
        return cms.Tree.Normalize(JsonNode.Parse(json));
    }

    [Fact]
    public void Unbekannter_Typ_wird_abgelehnt()
    {
        var ex = Assert.Throws<BlockValidationException>(() => Normalize("""[{"type":"nope","settings":{}}]"""));
        Assert.Contains("Unbekannter Blocktyp", ex.Message);
    }

    [Fact]
    public void Kein_Array_wird_abgelehnt()
        => Assert.Throws<BlockValidationException>(() => Normalize("""{"type":"heading"}"""));

    [Fact]
    public void Ungueltige_und_doppelte_Ids_werden_ersetzt()
    {
        var blocks = Normalize("""
            [{"id":"b_aaaaaaaaaaaa","type":"heading","settings":{}},
             {"id":"b_aaaaaaaaaaaa","type":"heading","settings":{}},
             {"id":"<script>","type":"heading","settings":{}}]
            """);
        Assert.Equal("b_aaaaaaaaaaaa", blocks[0].Id);
        Assert.NotEqual(blocks[0].Id, blocks[1].Id);
        Assert.True(CmsIds.IsValid(blocks[2].Id, "b_"));
    }

    [Fact]
    public void Unbekannte_Felder_fallen_weg_und_Vorgaben_werden_gesetzt()
    {
        var b = Normalize("""[{"type":"heading","settings":{"evil":"x","level":"9"}}]""")[0];
        Assert.False(b.Settings.ContainsKey("evil"));
        Assert.Equal("2", BlockTree.AsString(b.Settings["level"]));      // ungültig -> Vorgabe des Typs
        Assert.Equal("Überschrift", BlockTree.AsString(b.Settings["text"])); // Vorgabe
    }

    [Fact]
    public void Text_html_wird_bereinigt()
    {
        var b = Normalize("""[{"type":"text","settings":{"html":"<p onclick=\"x()\">Hi<script>alert(1)</script><a href=\"javascript:alert(1)\">l</a></p>"}}]""")[0];
        var html = BlockTree.AsString(b.Settings["html"]);
        Assert.DoesNotContain("script", html);
        Assert.DoesNotContain("onclick", html);
        Assert.DoesNotContain("javascript:", html);
        Assert.Contains("Hi", html);
    }

    [Fact]
    public void Raw_html_bleibt_unveraendert()
    {
        var b = Normalize("""[{"type":"raw-html","settings":{"html":"<script>ok()</script>"}}]""")[0];
        Assert.Equal("<script>ok()</script>", BlockTree.AsString(b.Settings["html"]));
    }

    [Fact]
    public void Url_Felder_lassen_nur_sichere_Adressen_zu()
    {
        var b = Normalize("""[{"type":"button","settings":{"href":"javascript:alert(1)"}},{"type":"button","settings":{"href":"/kontakt"}}]""");
        Assert.Equal("", BlockTree.AsString(b[0].Settings["href"]));
        Assert.Equal("/kontakt", BlockTree.AsString(b[1].Settings["href"]));
    }

    [Fact]
    public void Row_hat_ein_bis_sechs_Slots()
    {
        var b = Normalize("""[{"type":"columns","settings":{"columns":"3"},"slots":[[{"type":"heading","settings":{}}]]}]""")[0];
        Assert.Equal(3, b.Slots!.Count);
        Assert.Single(b.Slots[0]);
        Assert.Empty(b.Slots[2]);

        var tooMany = Normalize("""[{"type":"columns","settings":{"columns":"9"}}]""")[0];
        Assert.Equal(2, tooMany.Slots!.Count); // ungültige Auswahl -> Vorgabe "2"

        var six = Normalize("""[{"type":"columns","settings":{"columns":"6"}}]""")[0];
        Assert.Equal(6, six.Slots!.Count);
        Assert.Equal([17, 17, 17, 17, 16, 16], Widths(six));
    }

    private static int[] Widths(MasCMS.PageBuilder.Model.Block b)
        => ((JsonArray)b.Settings["widths"]!).Select(n => int.Parse(BlockTree.AsString(n))).ToArray();

    [Theory]
    [InlineData("[40,20,20,20]", 4, new[] { 40, 20, 20, 20 })]        // gültig bleibt
    [InlineData("[25,25,25]", 4, new[] { 25, 25, 25, 25 })]           // falsche Anzahl -> gleich breit
    [InlineData("[50,50,50,50]", 4, new[] { 25, 25, 25, 25 })]        // Summe 200 -> anteilig
    [InlineData("[1,1,98]", 3, new[] { 5, 5, 90 })]                    // mindestens 5 %
    [InlineData("[33,33,33]", 3, new[] { 33, 33, 34 })]                // Rest an die letzte Spalte
    [InlineData("[\"x\",50]", 2, new[] { 50, 50 })]                   // Unlesbares -> gleich breit
    [InlineData("null", 3, new[] { 34, 33, 33 })]                      // fehlend -> gleich breit
    public void Row_Breiten_werden_auf_100_Prozent_gebracht(string widths, int columns, int[] expected)
    {
        var b = Normalize("[{\"type\":\"columns\",\"settings\":{\"columns\":\"" + columns + "\",\"widths\":" + widths + "}}]")[0];
        Assert.Equal(expected, Widths(b));
        Assert.Equal(100, Widths(b).Sum());
    }

    [Fact]
    public void ColumnWidths_haelt_Summe_und_Minimum_in_allen_Faellen()
    {
        var random = new Random(7);
        for (var run = 0; run < 2000; run++)
        {
            var n = random.Next(1, 7);
            var values = Enumerable.Range(0, n).Select(_ => random.Next(-10, 300)).ToList();
            var result = ColumnWidths.Normalize(values, n);
            Assert.Equal(n, result.Length);
            Assert.Equal(100, result.Sum());
            Assert.All(result, w => Assert.True(w >= ColumnWidths.Min || n == 1));
        }
    }

    [Fact]
    public void Bilderliste_behaelt_nur_gueltige_Medien()
    {
        var json = """
        [{"type":"gallery","settings":{"images":[
            {"mediaId":"m_0123456789ab","alt":" Berg ","caption":"Morgens","extra":"weg"},
            {"mediaId":"../etc/passwd","alt":"böse"},
            "kein Objekt",
            {"mediaId":"m_ba9876543210"}
        ],"columns":"9"}}]
        """;
        var b = Normalize(json)[0];
        var images = (JsonArray)b.Settings["images"]!;
        Assert.Equal(2, images.Count);
        Assert.Equal("Berg", BlockTree.AsString(images[0]!["alt"]));
        Assert.Null(images[0]!["extra"]);
        Assert.Equal("", BlockTree.AsString(images[1]!["caption"]));
        Assert.Equal("3", BlockTree.AsString(b.Settings["columns"])); // ungültig -> Vorgabe
    }

    [Fact]
    public void Bilderliste_hoechstens_60_Bilder()
    {
        var items = string.Join(",", Enumerable.Range(0, 80).Select(i => $$"""{"mediaId":"m_{{i:x12}}"}"""));
        var b = Normalize("[{\"type\":\"slider\",\"settings\":{\"images\":[" + items + "],\"interval\":\"99\"}}]")[0];
        Assert.Equal(60, ((JsonArray)b.Settings["images"]!).Count);
        Assert.Equal(15, int.Parse(BlockTree.AsString(b.Settings["interval"])));
        Assert.Equal("original", BlockTree.AsString(b.Settings["ratio"])); // Vorgabe: Originalformat
    }

    [Fact]
    public void Bilder_aus_Galerie_zaehlen_als_verwendete_Medien()
    {
        using var cms = new TempCms();
        var blocks = cms.Tree.Normalize(JsonNode.Parse("""
            [{"type":"image","settings":{"mediaId":"m_00000000000a"}},
             {"type":"columns","settings":{"columns":"2"},"slots":[[],[{"type":"slider","settings":{"images":[{"mediaId":"m_00000000000b"},{"mediaId":"m_00000000000c"}]}}]]}]
            """));
        var ids = BlockWalker.ReferencedIds(blocks, cms.Registry, MasCMS.PageBuilder.Model.FieldKind.Media).ToList();
        Assert.Equal(["m_00000000000a", "m_00000000000b", "m_00000000000c"], ids);
        Assert.True(BlockWalker.NeedsScript(blocks, cms.Registry));
        Assert.False(BlockWalker.NeedsScript(blocks.Take(1), cms.Registry));
    }

    [Fact]
    public void Html_Block_hat_HTML_CSS_und_JS()
    {
        var b = Normalize("""[{"type":"raw-html","settings":{"html":"<b>x</b>","css":".a{color:red}","js":"alert(1)"}}]""")[0];
        Assert.Equal(".a{color:red}", BlockTree.AsString(b.Settings["css"]));
        Assert.Equal("alert(1)", BlockTree.AsString(b.Settings["js"]));
        var old = Normalize("""[{"type":"raw-html","settings":{"html":"<b>x</b>"}}]""")[0];
        Assert.Equal("", BlockTree.AsString(old.Settings["css"])); // ältere Blöcke bekommen leere Felder
    }

    [Fact]
    public void Tabs_brauchen_mindestens_einen_Abschnitt()
    {
        var b = Normalize("""[{"type":"tabs","settings":{"labels":[]}}]""")[0];
        Assert.Single(b.Slots!);
        Assert.Equal("Abschnitt", BlockTree.AsString(((JsonArray)b.Settings["labels"]!)[0]));
    }

    [Fact]
    public void Zu_tiefe_Verschachtelung_wird_abgelehnt()
    {
        var json = "{\"type\":\"heading\",\"settings\":{}}";
        for (var i = 0; i < BlockTree.MaxDepth + 2; i++)
            json = "{\"type\":\"columns\",\"settings\":{\"columns\":\"2\"},\"slots\":[[" + json + "],[]]}";
        Assert.Throws<BlockValidationException>(() => Normalize("[" + json + "]"));
    }

    [Fact]
    public void Zu_viele_Bloecke_werden_abgelehnt()
    {
        var items = string.Join(",", Enumerable.Repeat("{\"type\":\"spacer\",\"settings\":{}}", BlockTree.MaxBlocks + 1));
        Assert.Throws<BlockValidationException>(() => Normalize("[" + items + "]"));
    }

    [Fact]
    public void Tabelle_wird_rechteckig_aufgefuellt()
    {
        var b = Normalize("""[{"type":"table","settings":{"rows":[["a","b","c"],["d"]]}}]""")[0];
        var rows = (JsonArray)b.Settings["rows"]!;
        Assert.Equal(3, ((JsonArray)rows[1]!).Count);
    }

    [Fact]
    public void Medien_Id_muss_gueltig_sein()
    {
        var b = Normalize("""[{"type":"image","settings":{"mediaId":"../../etc"}}]""")[0];
        Assert.Equal("", BlockTree.AsString(b.Settings["mediaId"]));
    }
}
