using System.Text.Json;
using MasCMS.PageBuilder.Core;
using MasCMS.PageBuilder.Model;

namespace MasCMS.PageBuilder.Editor;

/// <summary>
/// Baut die Konfiguration für editor.js: Blocktypen mit Feldern und Vorgaben,
/// aktueller Baum, Revision, Endpunkte, Medien und Menüs.
/// Der Standard-Encoder von System.Text.Json maskiert &lt; &gt; &amp;, das JSON darf also in ein &lt;script&gt;.
/// </summary>
public sealed class EditorConfigBuilder
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    private readonly BlockRegistry _registry;

    public EditorConfigBuilder(BlockRegistry registry) => _registry = registry;

    public string Build(
        IReadOnlyList<Block> blocks,
        int revision,
        string saveUrl,
        string previewUrl,
        IReadOnlyList<EditorMediaOption> media,
        IReadOnlyList<EditorMenuOption> menus)
    {
        // Bildfelder und die Bildauswahl (Galerie, Slider) zeigen nur Bilder, Videofelder nur Videos.
        var images = media.Where(m => m.Kind == "image").ToList();
        var videos = media.Where(m => m.Kind == "video").ToList();
        var types = _registry.All.Select(t => new
        {
            id = t.Id,
            label = t.Label,
            description = t.Description,
            category = t.Category,
            icon = t.Icon,
            container = t.IsContainer,
            slotSource = t.SlotSource,
            defaults = t.CreateDefaults(),
            fields = t.Fields.Select(f => new
            {
                name = f.Name,
                label = f.Label,
                type = KindName(f.Kind),
                structural = f.Structural,
                max = f.Max,
                min = f.Min,
                showIf = f.ShowIf,
                options = f.Kind switch
                {
                    FieldKind.Media => images.Select(m => new { id = m.Id, name = m.Name }).ToList(),
                    FieldKind.Video => videos.Select(m => new { id = m.Id, name = m.Name }).ToList(),
                    FieldKind.Menu => menus.Select(m => new { id = m.Id, name = m.Name }).ToList(),
                    _ => f.Options.Select(o => new { id = o.Value, name = o.Label }).ToList()
                }
            })
        });

        var config = new
        {
            types,
            blocks,
            revision,
            saveUrl,
            previewUrl,
            media = images.Select(m => new { id = m.Id, name = m.Name, url = m.Url }),
            videos = videos.Select(m => new { id = m.Id, name = m.Name, url = m.Url })
        };
        return JsonSerializer.Serialize(config, Options);
    }

    private static string KindName(FieldKind kind) => kind switch
    {
        FieldKind.Text => "text",
        FieldKind.Textarea => "textarea",
        FieldKind.Url => "url",
        FieldKind.Html => "html",
        FieldKind.Raw => "raw",
        FieldKind.Checkbox => "checkbox",
        FieldKind.Number => "number",
        FieldKind.Select => "select",
        FieldKind.Color => "color",
        FieldKind.Media => "media",
        FieldKind.Menu => "menu",
        FieldKind.Strings => "strings",
        FieldKind.ListItems => "listitems",
        FieldKind.Table => "table",
        FieldKind.Widths => "widths",
        FieldKind.Images => "images",
        FieldKind.Video => "video",
        FieldKind.VideoUrl => "videourl",
        _ => "text"
    };
}
