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

    public MedienIndexModel(MediaService media, PageService pages, LayoutService layout, SiteService site, BlockRegistry registry)
    {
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
        void Add(IEnumerable<Block> blocks, string where)
        {
            foreach (var id in BlockWalker.ReferencedIds(blocks, _registry, FieldKind.Media).Distinct())
            {
                if (!Usage.TryGetValue(id, out var list)) Usage[id] = list = new();
                list.Add(where);
            }
        }
        foreach (var p in await _pages.GetAllAsync()) Add(p.Blocks, p.Title);
        var doc = await _layout.GetAsync();
        Add(doc.Header, "Kopfzeile");
        Add(doc.Footer, "Fusszeile");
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
        if (ok > 0) Flash = ok == 1 ? "1 Bild hochgeladen." : $"{ok} Bilder hochgeladen.";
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
        if (item == null) return Failed("Bild nicht gefunden.");
        await FillUsageAsync();
        if (Usage.TryGetValue(id, out var used) && used.Count > 0)
            return Failed($"«{item.Name}» wird noch verwendet ({string.Join(", ", used)}). Entfernen Sie es zuerst dort.");
        await _media.DeleteAsync(id);
        return Done($"«{item.Name}» gelöscht.");
    }
}
