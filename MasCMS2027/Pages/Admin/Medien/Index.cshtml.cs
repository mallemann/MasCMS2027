using MasCMS.PageBuilder.Core;
using MasCMS.PageBuilder.Model;
using MasCMS2027.Infrastructure;
using MasCMS2027.Models;
using MasCMS2027.Services;
using Microsoft.AspNetCore.Mvc;

namespace MasCMS2027.Pages.Admin.Medien;

// Grössere Anfragen erlauben (mehrere Bilder auf einmal); die Grenze je Datei prüft MediaService.
[RequestSizeLimit(60 * 1024 * 1024)]
[RequestFormLimits(MultipartBodyLengthLimit = 60 * 1024 * 1024)]
public class MedienIndexModel : AdminPageModel
{
    private readonly MediaService _media;
    private readonly PageService _pages;
    private readonly LayoutService _layout;
    private readonly SiteService _site;
    private readonly BlockRegistry _registry;
    private readonly MenuService _menus;

    public MedienIndexModel(MediaService media, PageService pages, LayoutService layout, SiteService site, BlockRegistry registry,
        MenuService menus)
    {
        _menus = menus;
        _media = media;
        _pages = pages;
        _layout = layout;
        _site = site;
        _registry = registry;
    }

    public List<MediaItem> Items { get; private set; } = new();

    /// <summary>Medien-Id → Titel der Seiten (bzw. «Kopfzeile»/«Fusszeile»), die das Bild verwenden.</summary>
    public Dictionary<string, List<string>> Usage { get; } = new();

    public int MaxMb { get; private set; }

    [BindProperty] public List<IFormFile> Files { get; set; } = new();

    public async Task OnGetAsync()
    {
        Items = await _media.GetAllAsync();
        MaxMb = (await _site.GetAsync()).MaxUploadMb;
        await FillUsageAsync();
    }

    private async Task FillUsageAsync()
    {
        var media = await _media.GetAllAsync();
        void Mark(string id, string where)
        {
            if (!Usage.TryGetValue(id, out var list)) Usage[id] = list = new();
            if (!list.Contains(where)) list.Add(where);
        }
        // Als Blockfeld (Bild, Galerie, Video) oder als Link auf /media/{datei} (z.B. PDF im Text).
        void Add(IEnumerable<Block> blocks, string where)
        {
            var list = blocks.ToList();
            foreach (var id in BlockWalker.ReferencedIds(list, _registry, FieldKind.Media)) Mark(id, where);
            if (list.Count == 0) return;
            var text = System.Text.Json.JsonSerializer.Serialize(list, JsonFile.Options);
            foreach (var m in media.Where(m => text.Contains("/media/" + m.File, StringComparison.OrdinalIgnoreCase))) Mark(m.Id, where);
        }
        foreach (var p in await _pages.GetAllAsync()) Add(p.Blocks, p.Title);
        var doc = await _layout.GetAsync();
        Add(doc.Header, "Kopfzeile");
        Add(doc.Footer, "Fusszeile");
        var menus = await _menus.GetAllAsync();
        foreach (var m in media.Where(m => MediaUsage.LinkedFromMenus(menus, m))) Mark(m.Id, "Menü");
    }

    public async Task<IActionResult> OnPostUploadAsync()
    {
        if (Files.Count == 0) return Failed("Bitte mindestens eine Datei wählen.");
        var maxMb = (await _site.GetAsync()).MaxUploadMb;
        var ok = 0;
        var errors = new List<string>();
        foreach (var file in Files.Take(20))
        {
            try { await _media.UploadAsync(file, maxMb); ok++; }
            catch (CmsValidationException ex) { errors.Add(ex.Message); }
        }
        if (errors.Count > 0) FlashError = string.Join(" ", errors);
        if (ok > 0) Flash = ok == 1 ? "1 Datei hochgeladen." : $"{ok} Dateien hochgeladen.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostRenameAsync(string id, string name)
    {
        try { await _media.RenameAsync(id, name); return Done("Name geändert."); }
        catch (CmsValidationException ex) { return Failed(ex.Message); }
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id)
    {
        var item = await _media.GetAsync(id);
        if (item == null) return Failed("Datei nicht gefunden.");
        await FillUsageAsync();
        if (Usage.TryGetValue(id, out var used) && used.Count > 0)
            return Failed($"«{item.Name}» wird noch verwendet ({string.Join(", ", used)}). Entfernen Sie es zuerst dort.");
        await _media.DeleteAsync(id);
        return Done($"«{item.Name}» gelöscht.");
    }
}
