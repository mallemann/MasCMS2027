using System.Text.Json;
using MasCMS.PageBuilder.Core;
using MasCMS.PageBuilder.Model;
using MasCMS2027.Infrastructure;
using MasCMS2027.Models;

namespace MasCMS2027.Services;

/// <summary>
/// Wo ein Medium vorkommt: als Bild/Video in einem Blockfeld oder als Link auf <c>/media/{datei}</c>
/// (z.B. ein PDF in einem Text, Button oder Menüeintrag). Beides zählt für Zugriff und «Verwendet».
/// </summary>
public static class MediaUsage
{
    public static bool Uses(IEnumerable<Block> blocks, MediaItem item, BlockRegistry registry)
    {
        var list = blocks as IReadOnlyCollection<Block> ?? blocks.ToList();
        if (list.Count == 0) return false;
        return BlockWalker.ReferencedIds(list, registry, FieldKind.Media).Contains(item.Id) || LinksTo(list, item);
    }

    /// <summary>Kommt die Adresse <c>/media/{datei}</c> irgendwo in den Einstellungen der Blöcke vor?</summary>
    public static bool LinksTo(IEnumerable<Block> blocks, MediaItem item)
        => JsonSerializer.Serialize(blocks, JsonFile.Options).Contains("/media/" + item.File, StringComparison.OrdinalIgnoreCase);

    public static bool LinkedFromMenus(IEnumerable<Menu> menus, MediaItem item)
        => JsonSerializer.Serialize(menus, JsonFile.Options).Contains("/media/" + item.File, StringComparison.OrdinalIgnoreCase);
}
