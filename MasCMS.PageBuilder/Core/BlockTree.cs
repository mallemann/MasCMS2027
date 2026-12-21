using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MasCMS.PageBuilder.Model;

namespace MasCMS.PageBuilder.Core;

/// <summary>Ungültiger Inhalt. Die Meldung ist für die Oberfläche gedacht (Deutsch).</summary>
public sealed class BlockValidationException(string message) : Exception(message);

/// <summary>
/// Prüft und normalisiert einen Blockbaum vor dem Speichern (Port von BlockTree.php):
/// bekannte Typen, Tiefe höchstens 8, höchstens 400 Blöcke, eindeutige IDs,
/// Feldwerte nach fester Regel je Feldart. Unbekannte Felder fallen weg.
/// Der Server ist die Quelle der Wahrheit: der Editor übernimmt nach dem Speichern die normalisierte Fassung.
/// </summary>
public sealed partial class BlockTree
{
    public const int MaxBlocks = 400;
    public const int MaxDepth = 8;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly BlockRegistry _registry;
    private readonly BlockHtmlSanitizer _sanitizer;

    public BlockTree(BlockRegistry registry, BlockHtmlSanitizer sanitizer)
    {
        _registry = registry;
        _sanitizer = sanitizer;
    }

    /// <summary>Normalisiert eine bereits typisierte Blockliste (z.B. Demo-Inhalt, Wiederherstellung).</summary>
    public List<Block> Normalize(IEnumerable<Block> blocks)
        => Normalize(JsonSerializer.SerializeToNode(blocks.ToList(), JsonOptions));

    /// <summary>Normalisiert eine Blockliste aus einer Anfrage (JSON-Array).</summary>
    public List<Block> Normalize(JsonNode? input)
    {
        if (input is not JsonArray array)
            throw new BlockValidationException("Der Inhalt muss eine Liste von Blöcken sein.");
        var count = 0;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        return NormalizeList(array, 0, ref count, ids);
    }

    private List<Block> NormalizeList(JsonArray blocks, int depth, ref int count, HashSet<string> ids)
    {
        if (depth > MaxDepth)
            throw new BlockValidationException($"Die Verschachtelung ist zu tief (höchstens {MaxDepth} Ebenen).");
        var result = new List<Block>();
        foreach (var node in blocks)
        {
            if (node is not JsonObject obj)
                throw new BlockValidationException("Ein Blockeintrag ist ungültig.");
            count++;
            if (count > MaxBlocks)
                throw new BlockValidationException($"Zu viele Blöcke (höchstens {MaxBlocks}).");
            result.Add(NormalizeBlock(obj, depth, ref count, ids));
        }
        return result;
    }

    private Block NormalizeBlock(JsonObject input, int depth, ref int count, HashSet<string> ids)
    {
        var typeId = AsString(input["type"]);
        var type = _registry.Get(typeId) ?? throw new BlockValidationException("Unbekannter Blocktyp.");

        var id = AsString(input["id"]);
        if (!CmsIds.IsValid(id, "b_") || ids.Contains(id))
            id = CmsIds.New("b_");
        ids.Add(id);

        var settings = NormalizeSettings(type, input["settings"] as JsonObject ?? new JsonObject());
        var block = new Block { Id = id, Type = typeId, Settings = settings };

        if (type.IsContainer)
        {
            var slotCount = SlotCount(type, settings);
            var slots = input["slots"] as JsonArray ?? new JsonArray();
            block.Slots = new List<List<Block>>(slotCount);
            for (var i = 0; i < slotCount; i++)
            {
                var child = i < slots.Count ? slots[i] : null;
                if (child is null) { block.Slots.Add(new List<Block>()); continue; }
                if (child is not JsonArray childList)
                    throw new BlockValidationException("Ein Container-Slot ist ungültig.");
                block.Slots.Add(NormalizeList(childList, depth + 1, ref count, ids));
            }
        }
        return block;
    }

    private JsonObject NormalizeSettings(IBlockType type, JsonObject input)
    {
        var defaults = type.CreateDefaults();
        var settings = new JsonObject();
        foreach (var field in type.Fields)
        {
            var raw = input.ContainsKey(field.Name) ? input[field.Name] : defaults[field.Name];
            settings[field.Name] = Coerce(field, raw, defaults[field.Name]);
        }

        // Spaltenbreiten passen zur Anzahl Spalten (Slots) und ergeben zusammen 100 %.
        foreach (var field in type.Fields.Where(f => f.Kind == FieldKind.Widths))
        {
            var values = IntList(settings[field.Name]);
            var count = type.IsContainer ? SlotCount(type, settings) : Math.Clamp(values.Count, 1, ColumnWidths.MaxColumns);
            settings[field.Name] = new JsonArray(ColumnWidths.Normalize(values, count).Select(v => (JsonNode?)JsonValue.Create(v)).ToArray());
        }

        // Tabs und Akkordeon brauchen mindestens einen Abschnitt.
        var source = type.SlotSource;
        if (source is not null && source != "columns")
        {
            if (settings[source] is not JsonArray list || list.Count == 0)
                settings[source] = new JsonArray("Abschnitt");
        }
        return settings;
    }

    private JsonNode? Coerce(FieldDef field, JsonNode? raw, JsonNode? fallback)
    {
        var max = field.Max > 0 ? field.Max : 5000;
        return field.Kind switch
        {
            FieldKind.Text or FieldKind.Textarea => Limit(AsString(raw).Trim(), max),
            FieldKind.Url => SafeUrl.Clean(AsString(raw)),
            // Unbekannte Adressen bleiben stehen, damit der Editor sie melden kann; ausgegeben werden sie nicht.
            FieldKind.VideoUrl => VideoEmbed.Parse(AsString(raw))?.PageUrl ?? SafeUrl.Clean(AsString(raw)),
            FieldKind.Html => _sanitizer.Sanitize(Limit(AsString(raw), 100_000)),
            FieldKind.Raw => Limit(AsString(raw), 100_000),
            FieldKind.Checkbox => AsBool(raw),
            FieldKind.Number => Number(raw, field, AsString(fallback)),
            FieldKind.Select => Select(raw, field, AsString(fallback)),
            FieldKind.Color => Color(raw),
            FieldKind.Media or FieldKind.Video => PrefixedId(raw, "m_"),
            FieldKind.Menu => PrefixedId(raw, "n_"),
            FieldKind.Strings => Strings(raw),
            FieldKind.ListItems => ListLevels.Normalize(raw),
            FieldKind.Table => Table(raw),
            FieldKind.Widths => new JsonArray(IntList(raw).Select(v => (JsonNode?)JsonValue.Create(v)).ToArray()),
            FieldKind.Images => Images(raw),
            _ => Limit(AsString(raw).Trim(), 2000),
        };
    }

    public int SlotCount(IBlockType type, JsonObject settings)
    {
        var source = type.SlotSource;
        if (source is null) return 0;
        if (source == "columns")
        {
            var n = int.TryParse(AsString(settings["columns"]), out var c) ? c : 2;
            return Math.Clamp(n, 1, ColumnWidths.MaxColumns);
        }
        var count = settings[source] is JsonArray list ? list.Count : 0;
        return Math.Clamp(count, 1, 12);
    }

    // ── Hilfen ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Liest einen Wert als Text. Funktioniert für Werte aus geparstem JSON (JsonElement)
    /// und für Werte, die im Code erzeugt wurden (string, int, bool …).
    /// </summary>
    public static string AsString(JsonNode? node)
    {
        if (node is not JsonValue value) return "";
        if (value.TryGetValue<string>(out var s)) return s;
        if (value.TryGetValue<JsonElement>(out var el))
            return el.ValueKind switch
            {
                JsonValueKind.String => el.GetString() ?? "",
                JsonValueKind.Number => el.GetRawText(),
                _ => ""
            };
        if (value.TryGetValue<int>(out var i)) return i.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (value.TryGetValue<long>(out var l)) return l.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (value.TryGetValue<double>(out var d)) return d.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return "";
    }

    public static bool AsBool(JsonNode? node)
    {
        if (node is not JsonValue value) return false;
        if (value.TryGetValue<bool>(out var b)) return b;
        if (value.TryGetValue<JsonElement>(out var el))
        {
            if (el.ValueKind == JsonValueKind.True) return true;
            if (el.ValueKind == JsonValueKind.False) return false;
        }
        return AsString(node) is "1" or "on" or "true";
    }

    private static string Limit(string value, int max) => value.Length <= max ? value : value[..max];

    private static int Number(JsonNode? raw, FieldDef field, string fallback)
    {
        var n = int.TryParse(AsString(raw), out var v) ? v : int.TryParse(fallback, out var f) ? f : field.Min;
        return Math.Clamp(n, field.Min, field.Max);
    }

    /// <summary>Wert aus den Optionen; sonst die Vorgabe des Blocktyps, sonst die erste Option.</summary>
    private static string Select(JsonNode? raw, FieldDef field, string fallback)
    {
        var value = AsString(raw);
        if (field.Options.Any(o => o.Value == value)) return value;
        if (field.Options.Any(o => o.Value == fallback)) return fallback;
        return field.Options.Count > 0 ? field.Options[0].Value : "";
    }

    private static string Color(JsonNode? raw)
    {
        var value = AsString(raw);
        return ColorPattern().IsMatch(value) ? value.ToLowerInvariant() : "#000000";
    }

    private static string PrefixedId(JsonNode? raw, string prefix)
    {
        var value = AsString(raw);
        return CmsIds.IsValid(value, prefix) ? value : "";
    }

    private static JsonArray Strings(JsonNode? raw)
    {
        var result = new JsonArray();
        if (raw is not JsonArray list) return result;
        foreach (var item in list)
        {
            if (result.Count >= 40) break;
            var text = Limit(AsString(item).Trim(), 300);
            if (text.Length > 0) result.Add(text);
        }
        return result;
    }

    /// <summary>Ganze Zahlen aus einer Liste; Unlesbares wird 0 (führt bei Breiten zu gleich breiten Spalten).</summary>
    public static List<int> IntList(JsonNode? raw)
    {
        var result = new List<int>();
        if (raw is not JsonArray list) return result;
        foreach (var item in list.Take(ColumnWidths.MaxColumns + 6))
        {
            var text = AsString(item);
            result.Add(double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d)
                ? (int)Math.Round(d, MidpointRounding.AwayFromZero) : 0);
        }
        return result;
    }

    public const int MaxImages = 60;

    /// <summary>Bilderliste: nur Einträge mit gültiger Medien-Id, Texte gekürzt, höchstens 60.</summary>
    private static JsonArray Images(JsonNode? raw)
    {
        var result = new JsonArray();
        if (raw is not JsonArray list) return result;
        foreach (var item in list)
        {
            if (result.Count >= MaxImages) break;
            if (item is not JsonObject obj) continue;
            var mediaId = PrefixedId(obj["mediaId"], "m_");
            if (mediaId.Length == 0) continue;
            result.Add(new JsonObject
            {
                ["mediaId"] = mediaId,
                ["alt"] = Limit(AsString(obj["alt"]).Trim(), 300),
                ["caption"] = Limit(AsString(obj["caption"]).Trim(), 300),
            });
        }
        return result;
    }

    private static JsonArray Table(JsonNode? raw)
    {
        var rows = new List<List<string>>();
        if (raw is JsonArray list)
        {
            foreach (var row in list)
            {
                if (rows.Count >= 40) break;
                if (row is not JsonArray cells) continue;
                var r = new List<string>();
                foreach (var cell in cells)
                {
                    if (r.Count >= 12) break;
                    r.Add(Limit(AsString(cell).Trim(), 500));
                }
                if (r.Count == 0) r.Add("");
                rows.Add(r);
            }
        }
        if (rows.Count == 0) rows.Add(new List<string> { "" });
        var width = rows.Max(r => r.Count);
        var result = new JsonArray();
        foreach (var r in rows)
        {
            while (r.Count < width) r.Add("");
            result.Add(new JsonArray(r.Select(c => (JsonNode?)JsonValue.Create(c)).ToArray()));
        }
        return result;
    }

    [GeneratedRegex("^#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{6})$")]
    private static partial Regex ColorPattern();
}
