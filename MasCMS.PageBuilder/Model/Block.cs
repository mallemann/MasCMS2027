using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace MasCMS.PageBuilder.Model;

/// <summary>
/// Ein Block im Inhaltsbaum. Gleiches Format wie die PHP-Version von MasCMS:
/// <c>{ "id": "b_…", "type": "heading", "settings": { … }, "slots": [[…], […]] }</c>.
/// <see cref="Slots"/> gibt es nur bei Containern (Spalten, Tabs, Akkordeon).
/// </summary>
public sealed class Block
{
    public string Id { get; set; } = "";
    public string Type { get; set; } = "";
    public JsonObject Settings { get; set; } = new();

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<List<Block>>? Slots { get; set; }
}
