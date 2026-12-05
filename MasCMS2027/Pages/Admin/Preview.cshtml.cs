using MasCMS2027.Models;
using MasCMS2027.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MasCMS2027.Pages.Admin;

/// <summary>Zeigt einen ungespeicherten Editor-Stand in der öffentlichen Vorlage (im iframe des Editors).</summary>
public class PreviewModel : PageModel
{
    private readonly PreviewStore _previews;
    private readonly PageService _pages;
    private readonly LayoutService _layout;
    private readonly SiteService _site;
    private readonly PublicPageBuilder _builder;

    public PreviewModel(PreviewStore previews, PageService pages, LayoutService layout, SiteService site, PublicPageBuilder builder)
    {
        _previews = previews;
        _pages = pages;
        _layout = layout;
        _site = site;
        _builder = builder;
    }

    public PublicPageModel View { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(string key)
    {
        var draft = _previews.Get(key ?? "", User.Identity?.Name ?? "");
        if (draft == null) return NotFound();
        Response.Headers.CacheControl = "no-store";

        if (draft.Kind == "page")
        {
            var page = await _pages.GetAsync(draft.PageId);
            if (page == null) return NotFound();
            View = await _builder.BuildAsync(HttpContext, page, blocksOverride: draft.Blocks, isPreview: true,
                previewNote: page.IsPublished ? "" : "Entwurf");
            return Page();
        }

        // Kopf- oder Fusszeile: Entwurf auf der Startseite (oder einer Beispielfläche) zeigen.
        var current = await _layout.GetAsync();
        var layout = new LayoutDoc
        {
            Revision = current.Revision,
            Header = draft.Kind == "header" ? draft.Blocks : current.Header,
            Footer = draft.Kind == "footer" ? draft.Blocks : current.Footer
        };
        var site = await _site.GetAsync();
        var home = await _pages.GetAsync(site.HomePageId);
        View = await _builder.BuildAsync(HttpContext, home, layoutOverride: layout, isPreview: true,
            previewNote: draft.Kind == "header" ? "Kopfzeile" : "Fusszeile",
            message: home == null ? "<p class=\"block-text\">Beispielinhalt. Legen Sie eine Startseite fest, um die Kopf- und Fusszeile mit echtem Inhalt zu sehen.</p>" : null);
        return Page();
    }
}
