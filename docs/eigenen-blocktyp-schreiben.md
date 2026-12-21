# Eigenen Blocktyp schreiben

Ein Blocktyp besteht aus zwei Teilen: einer **Klasse** (Felder, Vorgaben) und einem **Razor-Partial** (Ausgabe). Der Kern muss nicht geändert werden.

## Beispiel: Zitat

### 1. Klasse

In MasCMS2027 (oder in der Bibliothek), z.B. `MasCMS2027\Blocks\QuoteBlock.cs`:

```csharp
using System.Text.Json.Nodes;
using MasCMS.PageBuilder.Core;
using MasCMS.PageBuilder.Model;

public sealed class QuoteBlock : BlockTypeBase
{
    public override string Id => "quote";
    public override string Label => "Zitat";
    public override string Description => "Hervorgehobenes Zitat mit Quelle.";
    public override string Icon => "quote";          // Bootstrap-Icons-Name ohne "bi-"
    public override int Order => 45;                 // Position in der Palette
    public override string PartialPath => "/Pages/Shared/Blocks/_quote.cshtml";

    public override IReadOnlyList<FieldDef> Fields { get; } =
    [
        new FieldDef { Name = "text", Label = "Zitat", Kind = FieldKind.Textarea, Max = 1000 },
        FieldDef.Text("source", "Quelle", 200),
        FieldDef.Align(),
    ];

    public override JsonObject CreateDefaults() => new()
    {
        ["text"] = "Ein guter Satz.", ["source"] = "", ["align"] = "left"
    };
}
```

### 2. Partial

`MasCMS2027\Pages\Shared\Blocks\_quote.cshtml`:

```cshtml
@model MasCMS.PageBuilder.Rendering.BlockView
<blockquote class="block block-quote @Model.AlignClass()">
    <p>@Model.Str("text")</p>
    @if (Model.Str("source").Length > 0)
    {
        <cite>@Model.Str("source")</cite>
    }
</blockquote>
```

`@Model.Str(…)` gibt Text HTML-kodiert aus. `Html.Raw` nur für Felder der Art `Html` (bereinigt) oder `Raw`.

### 3. Registrieren

In `Program.cs` nach `AddMasPageBuilder()`:

```csharp
builder.Services.AddSingleton<IBlockType, QuoteBlock>();
```

Fertig: Der Block erscheint in der Palette, `BlockTree` prüft die Werte. Im Editor stehen einfache Felder
(Text, Link, Auswahl, Häkchen …) in der Leiste über dem offenen Block, Textfelder und Listen in einem kleinen Formular im Block.
Die Arbeitsfläche zeigt eigene Blocktypen als Platzhalter mit Icon und Namen; wer eine echte Vorschau will,
ergänzt in `editor.js` einen Fall in `body()` und trägt direkt bearbeitbare Felder in `INLINE` ein.

## Feldarten

| `FieldKind` | Im Editor | Prüfung |
|---|---|---|
| `Text`, `Textarea` | Eingabefeld | gekürzt auf `Max` |
| `Url` | Eingabefeld | nur http(s), mailto, tel, `/pfad`, `#anker` |
| `Html` | Summernote | Allow-List (`BlockHtmlSanitizer`) |
| `Raw` | Textfeld (Code) | nur Länge – **ungefiltert** |
| `Checkbox` | Häkchen | `true`/`false` |
| `Number` | Zahl | zwischen `Min` und `Max` |
| `Select` | Auswahl | nur Werte aus `Options`, sonst die erste Option |
| `Color` | Farbwähler | `#rgb` oder `#rrggbb` |
| `Media` | Bildauswahl | Id `m_…` |
| `Video` | Auswahl der MP4 aus den Medien | Id `m_…` |
| `VideoUrl` | Eingabefeld | Link von YouTube oder Vimeo, einheitlich geschrieben; andere Adressen wie `Url` |
| `Menu` | Menüauswahl | Id `n_…` |
| `Strings` | Liste von Texten | höchstens 40 Einträge à 300 Zeichen |
| `ListItems` | Liste von Texten mit Ebenen (Tabulatoren am Anfang) | höchstens 100 Einträge à 300 Zeichen, vier Ebenen, keine übersprungen |
| `Table` | Zellraster | höchstens 40 × 12, rechteckig aufgefüllt |
| `Widths` | Breiten in % (Vorlagen, Felder; bei Rows auch Ziehen) | passend zur Anzahl Slots, je ≥ 5 %, Summe 100 |
| `Images` | Bildstreifen mit «+ Bilder», Ziehen, Alternativtext, Legende | gültige Medien-Ids, höchstens 60 |

Mit `ShowIf = "feld"` zeigt der Editor ein Feld in der Leiste nur, wenn das Häkchen `feld` im selben Block gesetzt ist.

Bei ungültigen Werten in `Select`- und `Number`-Feldern gilt die Vorgabe aus `CreateDefaults()`.
Im Partial liefert `Model.Images("feld")` die Bilder mit aufgelöster Adresse, `Model.Widths("feld", n)` die Breiten.

Braucht ein Blocktyp auf der Website ein Skript, setzt er `NeedsScript => true`; die Seite lädt dann `blocks.js`
(ein eigenes Skript hängt man in `_PublicPage.cshtml` an dieselbe Bedingung).

## Container

Ein Container nimmt weitere Blöcke auf. Zwei Varianten:

- `SlotSource => "columns"` und ein Auswahlfeld `columns` mit `Structural = true`: Anzahl Slots = Zahl (1–6). Ein Feld der Art `Widths` passt sich der Anzahl an.
- `SlotSource => "labels"` (o.ä.) und ein Feld der Art `Strings` mit `Structural = true`: ein Slot je Eintrag (1–12).

Dazu `IsContainer => true`. Im Partial die Slots so ausgeben:

```cshtml
@for (var i = 0; i < Model.SlotCount; i++)
{
    <div>@await Html.RenderBlocksAsync(Model.Slot(i), Model.Context)</div>
}
```

## Mitgelieferten Block anders darstellen

Ein Typ mit derselben `Id`, der **nach** `AddMasPageBuilder()` registriert wird, ersetzt den mitgelieferten. Wer nur das Aussehen ändern will, legt in der App ein Partial mit demselben Pfad an (z.B. `Views\Shared\MasBlocks\_heading.cshtml`) – Dateien der App haben Vorrang vor der Bibliothek.
