using System.Text.Json.Nodes;
using MasCMS.PageBuilder.Core;
using MasCMS.PageBuilder.Model;

namespace MasCMS.PageBuilder.Blocks;

// Die mitgelieferten Blocktypen. Jeder Typ beschreibt Felder und Vorgaben;
// die Ausgabe steht im gleichnamigen Partial unter Views/Shared/MasBlocks/.

public sealed class HeadingBlock : BlockTypeBase
{
    public override string Id => "heading";
    public override string Label => "Überschrift";
    public override string Description => "Titel in vier Grössen.";
    public override string Icon => "type-h1";
    public override int Order => 10;
    public override IReadOnlyList<FieldDef> Fields { get; } =
    [
        FieldDef.Text("text", "Text", 300),
        FieldDef.Select("level", "Ebene", ("1", "Überschrift 1"), ("2", "Überschrift 2"), ("3", "Überschrift 3"), ("4", "Überschrift 4")),
        FieldDef.Align(),
    ];
    public override JsonObject CreateDefaults() => new() { ["text"] = "Überschrift", ["level"] = "2", ["align"] = "left" };
}

public sealed class TextBlock : BlockTypeBase
{
    public override string Id => "text";
    public override string Label => "Text";
    public override string Description => "Fliesstext mit Auszeichnung, Listen und Links.";
    public override string Icon => "text-paragraph";
    public override int Order => 20;
    public override IReadOnlyList<FieldDef> Fields { get; } =
    [
        new FieldDef { Name = "html", Label = "Text", Kind = FieldKind.Html, Max = 100_000 },
    ];
    public override JsonObject CreateDefaults() => new() { ["html"] = "<p>Text schreiben …</p>" };
}

public sealed class ImageBlock : BlockTypeBase
{
    public override string Id => "image";
    public override string Label => "Bild";
    public override string Description => "Bild aus der Medienverwaltung.";
    public override string Category => "Medien";
    public override string Icon => "image";
    public override int Order => 30;
    public override IReadOnlyList<FieldDef> Fields { get; } =
    [
        new FieldDef { Name = "mediaId", Label = "Bild", Kind = FieldKind.Media },
        FieldDef.Text("alt", "Alternativtext", 300),
        FieldDef.Text("caption", "Bildlegende", 300),
        FieldDef.Select("width", "Breite", ("small", "Klein"), ("medium", "Mittel"), ("wide", "Inhalt")),
        FieldDef.Align(),
        FieldDef.Url("href", "Link (optional)"),
        FieldDef.Check("newTab", "Link in neuem Tab"),
    ];
    public override JsonObject CreateDefaults() => new()
    {
        ["mediaId"] = "", ["alt"] = "", ["caption"] = "", ["width"] = "wide",
        ["align"] = "center", ["href"] = "", ["newTab"] = false
    };
}

public sealed class GalleryBlock : BlockTypeBase
{
    public override string Id => "gallery";
    public override string Label => "Galerie";
    public override string Description => "Bilder im Raster, Klick öffnet das Grossbild.";
    public override string Category => "Medien";
    public override string Icon => "grid-3x3-gap";
    public override int Order => 32;
    public override bool NeedsScript => true;
    public override IReadOnlyList<FieldDef> Fields { get; } =
    [
        new FieldDef { Name = "images", Label = "Bilder", Kind = FieldKind.Images },
        FieldDef.Select("columns", "Spalten", ("2", "2"), ("3", "3"), ("4", "4"), ("5", "5"), ("6", "6")),
        FieldDef.Select("ratio", "Format", ("square", "Quadrat"), ("4-3", "4:3"), ("3-2", "3:2"), ("16-9", "16:9"), ("original", "Original")),
        FieldDef.Select("gap", "Abstand", ("sm", "Klein"), ("md", "Mittel"), ("lg", "Gross")),
        FieldDef.Check("captions", "Legenden zeigen"),
        FieldDef.Check("lightbox", "Grossbild beim Klick"),
    ];
    public override JsonObject CreateDefaults() => new()
    {
        ["images"] = new JsonArray(), ["columns"] = "3", ["ratio"] = "4-3", ["gap"] = "md", ["captions"] = true, ["lightbox"] = true
    };
}

public sealed class SliderBlock : BlockTypeBase
{
    public override string Id => "slider";
    public override string Label => "Slider";
    public override string Description => "Bilder zum Durchblättern, auf Wunsch automatisch.";
    public override string Category => "Medien";
    public override string Icon => "images";
    public override int Order => 34;
    public override bool NeedsScript => true;
    public override IReadOnlyList<FieldDef> Fields { get; } =
    [
        new FieldDef { Name = "images", Label = "Bilder", Kind = FieldKind.Images },
        FieldDef.Select("ratio", "Format", ("original", "Original"), ("16-9", "16:9"), ("21-9", "21:9"), ("3-2", "3:2"), ("4-3", "4:3"), ("square", "Quadrat")),
        FieldDef.Check("arrows", "Pfeile"),
        FieldDef.Check("dots", "Punkte"),
        FieldDef.Check("captions", "Legenden"),
        FieldDef.Check("autoplay", "Automatisch wechseln"),
        new FieldDef { Name = "interval", Label = "Sekunden", Kind = FieldKind.Number, Min = 3, Max = 15 },
    ];
    public override JsonObject CreateDefaults() => new()
    {
        ["images"] = new JsonArray(), ["ratio"] = "original", ["arrows"] = true, ["dots"] = true,
        ["captions"] = true, ["autoplay"] = false, ["interval"] = 5
    };
}

public sealed class VideoBlock : BlockTypeBase
{
    public override string Id => "video";
    public override string Label => "Video";
    public override string Description => "Video von YouTube oder Vimeo (Link) oder MP4 aus der Medienverwaltung.";
    public override string Category => "Medien";
    public override string Icon => "camera-video";
    public override int Order => 36;
    public override IReadOnlyList<FieldDef> Fields { get; } =
    [
        new FieldDef { Name = "url", Label = "Video-Link", Kind = FieldKind.VideoUrl },
        new FieldDef { Name = "mediaId", Label = "oder MP4", Kind = FieldKind.Video },
        new FieldDef { Name = "posterId", Label = "Vorschaubild (MP4)", Kind = FieldKind.Media },
        FieldDef.Text("caption", "Legende", 300),
        FieldDef.Select("width", "Breite", ("small", "Klein"), ("medium", "Mittel"), ("wide", "Inhalt")),
        FieldDef.Align(),
        FieldDef.Check("loop", "Endlos wiederholen"),
    ];
    public override JsonObject CreateDefaults() => new()
    {
        ["url"] = "", ["mediaId"] = "", ["posterId"] = "", ["caption"] = "", ["width"] = "medium", ["align"] = "center", ["loop"] = false
    };
}

public sealed class ButtonBlock : BlockTypeBase
{
    public override string Id => "button";
    public override string Label => "Button";
    public override string Description => "Verweis als Schaltfläche.";
    public override string Icon => "hand-index";
    public override int Order => 40;
    public override IReadOnlyList<FieldDef> Fields { get; } =
    [
        FieldDef.Text("label", "Beschriftung", 120),
        FieldDef.Url("href", "Link"),
        FieldDef.Select("variant", "Darstellung", ("primary", "Gefüllt"), ("secondary", "Rand"), ("ghost", "Nur Text")),
        FieldDef.Align(),
        FieldDef.Check("newTab", "In neuem Tab öffnen"),
    ];
    public override JsonObject CreateDefaults() => new()
    {
        ["label"] = "Weiter", ["href"] = "/", ["variant"] = "primary", ["align"] = "left", ["newTab"] = false
    };
}

public sealed class ListBlock : BlockTypeBase
{
    public override string Id => "list";
    public override string Label => "Liste";
    public override string Description => "Aufzählung oder nummerierte Liste, mit Unterpunkten.";
    public override string Icon => "list-ul";
    public override int Order => 50;
    public override IReadOnlyList<FieldDef> Fields { get; } =
    [
        FieldDef.Check("ordered", "Nummerieren"),
        new FieldDef { Name = "items", Label = "Einträge", Kind = FieldKind.ListItems },
    ];
    public override JsonObject CreateDefaults() => new()
    {
        ["ordered"] = false, ["items"] = new JsonArray("Erster Punkt", "Zweiter Punkt")
    };
}

public sealed class TableBlock : BlockTypeBase
{
    public override string Id => "table";
    public override string Label => "Tabelle";
    public override string Description => "Einfache Tabelle mit optionaler Kopfzeile.";
    public override string Icon => "table";
    public override int Order => 60;
    public override IReadOnlyList<FieldDef> Fields { get; } =
    [
        FieldDef.Text("caption", "Beschriftung", 200),
        FieldDef.Check("hasHeader", "Erste Zeile ist die Kopfzeile"),
        FieldDef.Select("borders", "Rahmen", ("rows", "Zeilenlinien"), ("all", "Alle Zellen"), ("outer", "Nur aussen"),
            ("outer-rows", "Aussen und Zeilen"), ("header", "Nur unter Kopfzeile"), ("none", "Keine")),
        new FieldDef { Name = "rows", Label = "Zellen", Kind = FieldKind.Table },
    ];
    public override JsonObject CreateDefaults() => new()
    {
        ["caption"] = "", ["hasHeader"] = true, ["borders"] = "rows",
        ["rows"] = new JsonArray(new JsonArray("Spalte", "Spalte"), new JsonArray("Wert", "Wert"))
    };
}

public sealed class SpacerBlock : BlockTypeBase
{
    /// <summary>Wählbare Linienstärken in Pixel.</summary>
    public static readonly string[] LineWidths = ["1", "2", "3", "4", "6", "8", "10"];

    public override string Id => "spacer";
    public override string Label => "Abstand";
    public override string Description => "Leerraum oder Trennlinie.";
    public override string Category => "Layout";
    public override string Icon => "arrows-vertical";
    public override int Order => 70;
    public override IReadOnlyList<FieldDef> Fields { get; } =
    [
        FieldDef.Select("size", "Höhe", ("sm", "Klein"), ("md", "Mittel"), ("lg", "Gross"), ("xl", "Sehr gross")),
        FieldDef.Check("line", "Linie zeigen"),
        new FieldDef
        {
            Name = "lineWidth", Label = "Linienstärke", Kind = FieldKind.Select, ShowIf = "line",
            Options = LineWidths.Select(w => new FieldOption(w, w + " px")).ToList()
        },
    ];
    public override JsonObject CreateDefaults() => new() { ["size"] = "md", ["line"] = false, ["lineWidth"] = "1" };
}

public sealed class RawHtmlBlock : BlockTypeBase
{
    public override string Id => "raw-html";
    public override string Label => "HTML";
    public override string Description => "Eigenes HTML mit CSS und JavaScript. Ungefiltert, nur für die Administration.";
    public override string Icon => "code-slash";
    public override int Order => 80;
    public override string PartialPath => "/Views/Shared/MasBlocks/_rawhtml.cshtml";
    public override IReadOnlyList<FieldDef> Fields { get; } =
    [
        new FieldDef { Name = "html", Label = "HTML", Kind = FieldKind.Raw, Max = 100_000 },
        // CSS gilt nur für diesen Block (beim Ausgeben auf #blk-{id} beschränkt).
        new FieldDef { Name = "css", Label = "CSS", Kind = FieldKind.Raw, Max = 100_000 },
        // JavaScript läuft auf der Website und in der Vorschau, nicht im Editor.
        new FieldDef { Name = "js", Label = "JavaScript", Kind = FieldKind.Raw, Max = 100_000 },
    ];
    public override JsonObject CreateDefaults() => new() { ["html"] = "<p>HTML</p>", ["css"] = "", ["js"] = "" };
}

public sealed class ColumnsBlock : BlockTypeBase
{
    public override string Id => "columns";
    public override string Label => "Row";
    public override string Description => "Zeile mit 1–6 Spalten, Breiten in Prozent.";
    public override string Category => "Layout";
    public override string Icon => "layout-three-columns";
    public override int Order => 90;
    public override bool IsContainer => true;
    public override string? SlotSource => "columns";
    public override IReadOnlyList<FieldDef> Fields { get; } =
    [
        new FieldDef
        {
            Name = "columns", Label = "Anzahl", Kind = FieldKind.Select, Structural = true,
            Options = [new("1", "1 Spalte"), new("2", "2 Spalten"), new("3", "3 Spalten"), new("4", "4 Spalten"), new("5", "5 Spalten"), new("6", "6 Spalten")]
        },
        new FieldDef { Name = "widths", Label = "Breiten", Kind = FieldKind.Widths },
        FieldDef.Select("gap", "Abstand", ("sm", "Klein"), ("md", "Mittel"), ("lg", "Gross")),
        FieldDef.Select("stack", "Untereinander ab", ("tablet", "Tablet"), ("mobile", "Mobil"), ("never", "Nie")),
    ];
    public override JsonObject CreateDefaults() => new()
    {
        ["columns"] = "2", ["widths"] = new JsonArray(50, 50), ["gap"] = "md", ["stack"] = "tablet"
    };
}

public sealed class TabsBlock : BlockTypeBase
{
    public override string Id => "tabs";
    public override string Label => "Tabs";
    public override string Description => "Reiter mit Inhalt. Funktionieren ohne JavaScript.";
    public override string Category => "Layout";
    public override string Icon => "folder2";
    public override int Order => 100;
    public override bool IsContainer => true;
    public override string? SlotSource => "labels";
    public override IReadOnlyList<FieldDef> Fields { get; } =
    [
        new FieldDef { Name = "labels", Label = "Reiter", Kind = FieldKind.Strings, Structural = true },
    ];
    public override JsonObject CreateDefaults() => new() { ["labels"] = new JsonArray("Erster Reiter", "Zweiter Reiter") };
}

public sealed class AccordionBlock : BlockTypeBase
{
    public override string Id => "accordion";
    public override string Label => "Akkordeon";
    public override string Description => "Aufklappbare Abschnitte.";
    public override string Category => "Layout";
    public override string Icon => "chevron-bar-expand";
    public override int Order => 110;
    public override bool IsContainer => true;
    public override string? SlotSource => "titles";
    public override IReadOnlyList<FieldDef> Fields { get; } =
    [
        new FieldDef { Name = "titles", Label = "Abschnitte", Kind = FieldKind.Strings, Structural = true },
    ];
    public override JsonObject CreateDefaults() => new() { ["titles"] = new JsonArray("Abschnitt") };
}

public sealed class MenuBlock : BlockTypeBase
{
    public override string Id => "menu";
    public override string Label => "Menü";
    public override string Description => "Ein angelegtes Menü, horizontal oder vertikal.";
    public override string Category => "Navigation";
    public override string Icon => "menu-button-wide";
    public override int Order => 120;
    public override IReadOnlyList<FieldDef> Fields { get; } =
    [
        new FieldDef { Name = "menuId", Label = "Menü", Kind = FieldKind.Menu },
        FieldDef.Select("variant", "Darstellung", ("horizontal", "Horizontal"), ("vertical", "Vertikal")),
    ];
    public override JsonObject CreateDefaults() => new() { ["menuId"] = "", ["variant"] = "horizontal" };
}

public sealed class AccountBlock : BlockTypeBase
{
    public override string Id => "account";
    public override string Label => "Anmeldung";
    public override string Description => "Anmelden, oder zur Verwaltung, wenn schon ein Konto aktiv ist.";
    public override string Category => "Navigation";
    public override string Icon => "person-circle";
    public override int Order => 130;
}
