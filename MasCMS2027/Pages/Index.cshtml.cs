using MasCMS2027.Models;
using MasCMS2027.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MasCMS2027.Pages;

/// <summary>
/// Öffentliche Seiten: "/" ist die Startseite, "/{slug}" jede andere veröffentlichte Seite.
/// Entwürfe sind nicht erreichbar (404). Seiten mit Rolle verlangen eine Anmeldung.
/// </summary>
[AllowAnonymous]
public class PublicIndexModel : PageModel
{
    private readonly PageService _pages;
    private readonly SiteService _site;
    private readonly PublicPageBuilder _builder;

    public PublicIndexModel(PageService pages, SiteService site, PublicPageBuilder builder)
    {
        _pages = pages;
        _site = site;
        _builder = builder;
    }

    public PublicPageModel View { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(string? slug)
    {
        var site = await _site.GetAsync();
        CmsPage? page;

        if (string.IsNullOrEmpty(slug))
        {
            page = await _pages.GetAsync(site.HomePageId);
            if (page == null || !page.IsPublished)
            {
                View = await _builder.BuildAsync(HttpContext, null, message: EmptySiteMessage(), title: site.Name);
                return Page();
            }
        }
        else
        {
            page = await _pages.GetBySlugAsync(slug);
            if (page == null || !page.IsPublished) return NotFound();
            // Die Startseite hat nur eine Adresse: "/".
            if (page.Id == site.HomePageId) return RedirectPermanent(Url.Content("~/"));
        }

        if (!PageAccess.CanView(page, User))
            return User.Identity?.IsAuthenticated == true ? Forbid() : Challenge();

        // Seiten mit Rolle nicht in gemeinsamen Caches ablegen.
        if (page.VisibilityRole != CmsRoles.Public || User.Identity?.IsAuthenticated == true)
            Response.Headers.CacheControl = "private, no-store";

        View = await _builder.BuildAsync(HttpContext, page);
        return Page();
    }

    private string EmptySiteMessage()
    {
        var admin = Url.Content("~/Admin/Seiten");
        return "<h1 class=\"block block-heading\">Noch keine Startseite</h1>" +
               "<p class=\"block-text\">Diese Website hat noch keine veröffentlichte Startseite. " +
               $"In der <a href=\"{admin}\">Verwaltung</a> eine Seite anlegen, veröffentlichen und als Startseite festlegen.</p>";
    }
}
