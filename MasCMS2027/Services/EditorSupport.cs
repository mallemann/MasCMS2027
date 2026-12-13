using System.Text.Json;
using System.Text.Json.Nodes;
using MasCMS.PageBuilder.Core;
using MasCMS.PageBuilder.Editor;
using MasCMS.PageBuilder.Model;
using MasCMS2027.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace MasCMS2027.Services;

/// <summary>Gemeinsames für Seiten- und Layout-Editor: Konfiguration bauen, Anfragen lesen, Antworten formen.</summary>
public sealed class EditorSupport
{
    private readonly EditorConfigBuilder _config;
    private readonly BlockRegistry _registry;
    private readonly BlockTree _tree;
    private readonly MediaService _media;
    private readonly MenuService _menus;

    public EditorSupport(EditorConfigBuilder config, BlockRegistry registry, BlockTree tree, MediaService media, MenuService menus)
    {
        _config = config;
        _registry = registry;
        _tree = tree;
        _media = media;
        _menus = menus;
    }

    public IReadOnlyList<IBlockType> Types => _registry.All;

    public async Task<string> BuildConfigAsync(IReadOnlyList<Block> blocks, int revision, string saveUrl, string previewUrl, string pathBase)
    {
        var media = (await _media.GetAllAsync())
            .Select(m => new EditorMediaOption(m.Id, m.IsImage ? $"{m.Name} ({m.Width}×{m.Height})" : m.Name,
                pathBase + "/media/" + m.File, m.Kind))
            .ToList();
        var menus = (await _menus.GetAllAsync()).Select(m => new EditorMenuOption(m.Id, m.Name)).ToList();
        return _config.Build(blocks, revision, saveUrl, previewUrl, media, menus);
    }

    /// <summary>Liest {revision, blocks} aus dem Anfragekörper und normalisiert den Baum.</summary>
    public async Task<(int Revision, List<Block> Blocks)> ReadAsync(HttpRequest request)
    {
        JsonNode? body;
        try { body = await JsonSerializer.DeserializeAsync<JsonNode>(request.Body); }
        catch (JsonException) { throw new BlockValidationException("Die Anfrage ist kein gültiges JSON."); }
        var revision = body?["revision"] is JsonValue v && v.TryGetValue<int>(out var r) ? r : 0;
        return (revision, _tree.Normalize(body?["blocks"]));
    }

    public static JsonResult Json(object value, int status = 200)
        => new(value, JsonFile.Options) { StatusCode = status };

    public static JsonResult Error(string message, int status) => Json(new { error = message }, status);
}
