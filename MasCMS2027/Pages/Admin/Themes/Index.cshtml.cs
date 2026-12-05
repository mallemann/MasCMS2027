using MasCMS2027.Infrastructure;
using MasCMS2027.Services;
using Microsoft.AspNetCore.Mvc;

namespace MasCMS2027.Pages.Admin.Themes;

public class ThemesIndexModel : AdminPageModel
{
    private readonly ThemeService _themes;
    private readonly SiteService _site;

    public ThemesIndexModel(ThemeService themes, SiteService site)
    {
        _themes = themes;
        _site = site;
    }

    public List<ThemeInfo> Items { get; private set; } = new();
    public string Active { get; private set; } = "";
    public ThemeService Themes => _themes;

    public async Task OnGetAsync()
    {
        Items = _themes.GetAll();
        Active = (await _site.GetAsync()).Theme;
    }

    public async Task<IActionResult> OnPostActivateAsync(string id)
    {
        var theme = _themes.Get(id);
        if (theme == null) return Failed("Theme nicht gefunden.");
        var site = await _site.GetCopyAsync();
        site.Theme = theme.Id;
        await _site.SaveAsync(site);
        return Done($"Theme «{theme.Name}» ist aktiv.");
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id)
    {
        if ((await _site.GetAsync()).Theme == id) return Failed("Das aktive Theme kann nicht gelöscht werden.");
        try { _themes.Delete(id); return Done("Theme gelöscht."); }
        catch (CmsValidationException ex) { return Failed(ex.Message); }
    }
}
