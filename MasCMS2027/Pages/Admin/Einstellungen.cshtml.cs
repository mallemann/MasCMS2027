using MasCMS2027.Infrastructure;
using MasCMS2027.Models;
using MasCMS2027.Services;
using Microsoft.AspNetCore.Mvc;

namespace MasCMS2027.Pages.Admin;

public class EinstellungenModel : AdminPageModel
{
    private readonly SiteService _site;
    private readonly PageService _pages;

    public EinstellungenModel(SiteService site, PageService pages)
    {
        _site = site;
        _pages = pages;
    }

    [BindProperty] public string Name { get; set; } = "";
    [BindProperty] public string Tagline { get; set; } = "";
    [BindProperty] public string HomePageId { get; set; } = "";
    [BindProperty] public string LoginButton { get; set; } = "header";
    [BindProperty] public bool AllowIndexing { get; set; }
    [BindProperty] public int MaxUploadMb { get; set; } = 5;
    [BindProperty] public string ExtraCss { get; set; } = "";
    [BindProperty] public string PrimaryUrl { get; set; } = "";
    [BindProperty] public string RedirectsText { get; set; } = "";
    [BindProperty] public string TrackerScriptUrl { get; set; } = "";
    [BindProperty] public string TrackerSiteId { get; set; } = "";

    /// <summary>Adresse, unter der die Verwaltung gerade aufgerufen wird (Hinweis zur Hauptadresse).</summary>
    public string CurrentOrigin => Request.Scheme + "://" + Request.Host.Value;

    public List<CmsPage> Pages { get; private set; } = new();
    public string? Error { get; private set; }

    public async Task OnGetAsync()
    {
        var s = await _site.GetAsync();
        Name = s.Name;
        Tagline = s.Tagline;
        HomePageId = s.HomePageId;
        LoginButton = s.LoginButton;
        AllowIndexing = s.AllowIndexing;
        MaxUploadMb = s.MaxUploadMb;
        ExtraCss = s.ExtraCss;
        PrimaryUrl = s.PrimaryUrl;
        RedirectsText = SiteUrls.FormatRedirects(s.Redirects);
        TrackerScriptUrl = s.TrackerScriptUrl;
        TrackerSiteId = s.TrackerSiteId;
        Pages = await _pages.GetAllAsync();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        Pages = await _pages.GetAllAsync();
        var s = await _site.GetCopyAsync();
        s.Name = Name ?? "";
        s.Tagline = Tagline ?? "";
        s.HomePageId = Pages.Any(p => p.Id == HomePageId) ? HomePageId : "";
        s.LoginButton = LoginButton;
        s.AllowIndexing = AllowIndexing;
        s.MaxUploadMb = MaxUploadMb;
        s.ExtraCss = ThemeService.SafeCss(ExtraCss ?? "");
        try
        {
            s.PrimaryUrl = PrimaryUrl ?? "";
            s.Redirects = SiteUrls.ParseRedirects(RedirectsText);
            s.TrackerScriptUrl = TrackerScriptUrl ?? "";
            s.TrackerSiteId = TrackerSiteId ?? "";
            await _site.SaveAsync(s);
        }
        catch (CmsValidationException ex) { Error = ex.Message; return Page(); }
        return Done("Einstellungen gespeichert.");
    }
}
