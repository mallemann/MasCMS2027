using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MasCMS.PageBuilder.Core;
using MasCMS.PageBuilder.Model;

namespace MasCMS.PageBuilder.Rendering;

/// <summary>Modell eines Block-Partials: der Block, sein Typ und der Ausgabekontext, plus sichere Lesehilfen.</summary>
public sealed partial class BlockView
{
    public BlockView(Block block, IBlockType type, IBlockRenderContext context)
    {
        Block = block;
        Type = type;
        Context = context;
    }

    public Block Block { get; }
    public IBlockType Type { get; }
    public IBlockRenderContext Context { get; }

    public string Str(string key, string fallback = "")
    {
        var value = BlockTree.AsString(Block.Settings[key]);
        return value.Length > 0 ? value : fallback;
    }

    public bool Bool(string key) => BlockTree.AsBool(Block.Settings[key]);

    /// <summary>Wert aus einer festen Auswahl, sonst <paramref name="fallback"/>.</summary>
    public string Choice(string key, string fallback, params string[] allowed)
    {
        var value = Str(key);
        return allowed.Contains(value) ? value : fallback;
    }

    public List<string> Strings(string key)
        => Block.Settings[key] is JsonArray list
            ? list.Select(BlockTree.AsString).ToList()
            : new List<string>();

    public List<List<string>> Table(string key)
        => Block.Settings[key] is JsonArray rows
            ? rows.OfType<JsonArray>().Select(r => r.Select(BlockTree.AsString).ToList()).ToList()
            : new List<List<string>>();

    /// <summary>Spaltenbreiten in Prozent, passend zu <paramref name="count"/> Spalten (Summe 100).</summary>
    public int[] Widths(string key, int count)
        => ColumnWidths.Normalize(BlockTree.IntList(Block.Settings[key]), count);

    /// <summary>Bilder einer Bilderliste mit aufgelöster Adresse. Gelöschte Medien fallen weg.</summary>
    public List<BlockImage> Images(string key)
    {
        var result = new List<BlockImage>();
        if (Block.Settings[key] is not JsonArray list) return result;
        foreach (var item in list.OfType<JsonObject>())
        {
            var media = Context.GetMedia(BlockTree.AsString(item["mediaId"]));
            if (media is null || !media.IsImage) continue;
            result.Add(new BlockImage(media, BlockTree.AsString(item["alt"]), BlockTree.AsString(item["caption"])));
        }
        return result;
    }

    public IReadOnlyList<Block> Slot(int index)
        => Block.Slots is { } slots && index < slots.Count ? slots[index] : Array.Empty<Block>();

    public int SlotCount => Block.Slots?.Count ?? 0;

    public string AlignClass(string key = "align", string fallback = "left")
        => Choice(key, fallback, "left", "center", "right") switch
        {
            "center" => "align-center",
            "right" => "align-right",
            _ => "align-left"
        };

    /// <summary>Sichere Adresse aus einem URL-Feld, mit PathBase. Leer, wenn nicht erlaubt.</summary>
    public string Href(string key)
    {
        var clean = SafeUrl.Clean(Str(key));
        return clean.Length == 0 ? "" : Context.ResolveUrl(clean);
    }

    /// <summary>Block-Id, bereinigt für HTML-IDs.</summary>
    public string SafeId => NonIdChars().Replace(Block.Id, "");

    /// <summary>Zahl aus einem Zahlenfeld, begrenzt auf <paramref name="min"/>..<paramref name="max"/>.</summary>
    public int Int(string key, int fallback, int min, int max)
        => int.TryParse(Str(key), out var v) ? Math.Clamp(v, min, max) : fallback;

    [GeneratedRegex("[^a-zA-Z0-9_-]")]
    private static partial Regex NonIdChars();
}

/// <summary>Ein Bild aus einer Bilderliste (Galerie, Slider).</summary>
public sealed record BlockImage(MediaRef Media, string Alt, string Caption);
