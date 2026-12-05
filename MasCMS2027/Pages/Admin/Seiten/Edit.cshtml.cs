using MasCMS2027.Infrastructure;
using MasCMS2027.Models;
using MasCMS2027.Services;
using Microsoft.AspNetCore.Mvc;

namespace MasCMS2027.Pages.Admin.Seiten;

/// <summary>Seiteneinstellungen: Titel, Kurzname, Beschreibung, Status, Sichtbarkeit, Startseite.</summary>
public class SeitenEditModel : AdminPageModel
{
    private readonly PageService _pages;
    private readonly SiteService _site;
    private readonly RoleService _roles;

    public SeitenEditModel(PageService pages, SiteService site, RoleService roles)
    {
        _pages = pages;
        _site = site;
        _roles = roles;
    }

    [BindProperty(SupportsGet = true)] public string Id { get; set; } = "";
    [BindProperty] public string Title { get; set; } = "";
    [BindProperty] public string Slug { get; set; } = "";
    [BindProperty] public string MetaDescription { get; set; } = "";
    [BindProperty] public string Status { get; set; } = "draft";
    [BindProperty] public string VisibilityRole { get; set; } = CmsRoles.Public;
    [BindProperty] public bool IsHome { get; set; }

    public List<string> Roles { get; private set; } = new();
    public string? Error { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var page = await _pages.GetAsync(Id);
        if (page == null) return NotFound();
        Title = page.Title;
        Slug = page.Slug;
        MetaDescription = page.MetaDescription;
        Status = page.Status;
        VisibilityRole = page.VisibilityRole;
        IsHome = (await _site.GetAsync()).HomePageId == Id;
        Roles = await _roles.GetNamesAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (await _pages.GetAsync(Id) == null) return NotFound();
        Roles = await _roles.GetNamesAsync();
        if (VisibilityRole != CmsRoles.Public && !Roles.Contains(VisibilityRole))
        {
            Error = "Diese Rolle gibt es nicht.";
            return Page();
        }
        try
        {
            await _pages.UpdateSettingsAsync(Id, Title, Slug, MetaDescription, Status, VisibilityRole);

            var site = await _site.GetCopyAsync();
            if (IsHome && site.HomePageId != Id) { site.HomePageId = Id; await _site.SaveAsync(site); }
            else if (!IsHome && site.HomePageId == Id) { site.HomePageId = ""; await _site.SaveAsync(site); }
        }
        catch (CmsValidationException ex)
        {
            Error = ex.Message;
            return Page();
        }
        var hint = Status == "published" ? "" : " Die Seite ist ein Entwurf und öffentlich nicht sichtbar.";
        return Done("Einstellungen gespeichert." + hint, null, new { id = Id });
    }
}
