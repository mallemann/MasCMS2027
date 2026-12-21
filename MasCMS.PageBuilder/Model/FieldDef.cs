namespace MasCMS.PageBuilder.Model;

/// <summary>Feldarten im Inspector des Editors. Jede Art hat eine feste Prüfregel in <see cref="Core.BlockTree"/>.</summary>
public enum FieldKind
{
    Text, Textarea, Url, Html, Raw, Checkbox, Number, Select, Color, Media, Menu, Strings, Table,

    /// <summary>Spaltenbreiten in Prozent (Row). Anzahl = Slots des Containers, Summe 100.</summary>
    Widths,

    /// <summary>Bilderliste (Galerie, Slider): je Eintrag <c>mediaId</c>, <c>alt</c>, <c>caption</c>.</summary>
    Images,

    /// <summary>Video aus der Medienverwaltung (MP4), gespeichert als Medien-Id wie <see cref="Media"/>.</summary>
    Video,

    /// <summary>Link auf ein Video bei YouTube oder Vimeo, geprüft und vereinheitlicht durch <see cref="Core.VideoEmbed"/>.</summary>
    VideoUrl,

    /// <summary>Texte mit Ebenen (Liste): Tabulatoren am Anfang sind die Einrückung, siehe <see cref="Core.ListLevels"/>.</summary>
    ListItems
}

public sealed record FieldOption(string Value, string Label);

/// <summary>Beschreibt ein Einstellungsfeld eines Blocktyps.</summary>
public sealed class FieldDef
{
    public required string Name { get; init; }
    public required string Label { get; init; }
    public FieldKind Kind { get; init; } = FieldKind.Text;

    /// <summary>Höchstlänge (Text) bzw. Höchstwert (Zahl).</summary>
    public int Max { get; init; } = 5000;

    /// <summary>Mindestwert (nur Zahl).</summary>
    public int Min { get; init; }

    /// <summary>Strukturelles Feld: bestimmt die Anzahl der Slots eines Containers.</summary>
    public bool Structural { get; init; }

    /// <summary>Name eines Häkchens im selben Block: der Editor zeigt das Feld nur, wenn es gesetzt ist.</summary>
    public string? ShowIf { get; init; }

    public IReadOnlyList<FieldOption> Options { get; init; } = Array.Empty<FieldOption>();

    // ── Kurzformen für Blockdefinitionen ──────────────────────────────────────
    public static FieldDef Text(string name, string label, int max = 300)
        => new() { Name = name, Label = label, Kind = FieldKind.Text, Max = max };

    public static FieldDef Url(string name, string label)
        => new() { Name = name, Label = label, Kind = FieldKind.Url };

    public static FieldDef Check(string name, string label)
        => new() { Name = name, Label = label, Kind = FieldKind.Checkbox };

    public static FieldDef Select(string name, string label, params (string Value, string Label)[] options)
        => new()
        {
            Name = name, Label = label, Kind = FieldKind.Select,
            Options = options.Select(o => new FieldOption(o.Value, o.Label)).ToList()
        };

    public static FieldDef Align(string name = "align")
        => Select(name, "Ausrichtung", ("left", "Links"), ("center", "Zentriert"), ("right", "Rechts"));
}
