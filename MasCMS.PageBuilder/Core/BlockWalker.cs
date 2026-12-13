using MasCMS.PageBuilder.Model;

namespace MasCMS.PageBuilder.Core;

/// <summary>Durchläuft einen Blockbaum rekursiv, z.B. um verwendete Medien oder Menüs zu finden.</summary>
public static class BlockWalker
{
    public static IEnumerable<Block> All(IEnumerable<Block>? blocks)
    {
        if (blocks is null) yield break;
        foreach (var block in blocks)
        {
            yield return block;
            if (block.Slots is null) continue;
            foreach (var slot in block.Slots)
            foreach (var child in All(slot))
                yield return child;
        }
    }

    /// <summary>Kommt ein Blocktyp vor, der auf der Website <c>blocks.js</c> braucht?</summary>
    public static bool NeedsScript(IEnumerable<Block>? blocks, BlockRegistry registry)
        => All(blocks).Any(b => registry.Get(b.Type)?.NeedsScript == true);

    /// <summary>Alle Werte von Feldern der Art <paramref name="kind"/> (z.B. Medien-IDs).</summary>
    public static IEnumerable<string> ReferencedIds(IEnumerable<Block>? blocks, BlockRegistry registry, FieldKind kind)
    {
        foreach (var block in All(blocks))
        {
            var type = registry.Get(block.Type);
            if (type is null) continue;
            foreach (var field in type.Fields)
            {
                // Videos sind ebenfalls Medien (gleiche Ablage, gleiche Zugriffsregeln).
                if (field.Kind == kind || (kind == FieldKind.Media && field.Kind == FieldKind.Video))
                {
                    var value = BlockTree.AsString(block.Settings[field.Name]);
                    if (value.Length > 0) yield return value;
                }
                // Bilderlisten (Galerie, Slider) zählen als Medien.
                else if (kind == FieldKind.Media && field.Kind == FieldKind.Images && block.Settings[field.Name] is System.Text.Json.Nodes.JsonArray images)
                {
                    foreach (var image in images.OfType<System.Text.Json.Nodes.JsonObject>())
                    {
                        var value = BlockTree.AsString(image["mediaId"]);
                        if (value.Length > 0) yield return value;
                    }
                }
            }
        }
    }
}
