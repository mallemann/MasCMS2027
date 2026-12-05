using MasCMS2027.Infrastructure;
using MasCMS2027.Models;
using MasCMS2027.Services;
using Microsoft.AspNetCore.Mvc;

namespace MasCMS2027.Pages.Admin.Seiten;

public class SeitenIndexModel : AdminPageModel
{
    private readonly PageService _pages;
    private readonly SiteService _site;

    public SeitenIndexModel(PageService pages, SiteService site)
    {
        _pages = pages;
        _site = site;
    }

    public List<CmsPage> Items { get; private set; } = new();
    public string HomePageId { get; private set; } = "";

    [BindProperty] public string NewTitle { get; set; } = "";

    public async Task OnGetAsync()
    {
        Items = await _pages.GetAllAsync();
        HomePageId = (await _site.GetAsync()).HomePageId;
    }

    public async Task<IActionResult> OnPostCreateAsync()
    {
        try
        {
            var page = await _pages.CreateAsync(NewTitle);
            Flash = $"Seite «{page.Title}» angelegt. Sie ist ein Entwurf, bis Sie sie veröffentlichen.";
            return RedirectToPage("Builder", new { id = page.Id });
        }
        catch (CmsValidationException ex) { return Failed(ex.Message); }
    }

    public async Task<IActionResult> OnPostDuplicateAsync(string id)
    {
        try
        {
            var copy = await _pages.DuplicateAsync(id);
            return Done($"Kopie «{copy.Title}» angelegt (Entwurf).");
        }
        catch (CmsValidationException ex) { return Failed(ex.Message); }
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id)
    {
        var page = await _pages.GetAsync(id);
        if (page == null) return Failed("Seite nicht gefunden.");
        var site = await _site.GetAsync();
        if (site.HomePageId == id) return Failed("Die Startseite kann nicht gelöscht werden. Legen Sie zuerst eine andere Startseite fest.");
        await _pages.DeleteAsync(id);
        return Done($"Seite «{page.Title}» gelöscht. Eine Kopie liegt im Datenordner unter backups/deleted.");
    }
}
