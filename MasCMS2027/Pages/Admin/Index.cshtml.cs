using MasCMS2027.Models;
using MasCMS2027.Services;

namespace MasCMS2027.Pages.Admin;

public class AdminIndexModel : AdminPageModel
{
    private readonly PageService _pages;
    private readonly MediaService _media;
    private readonly MenuService _menus;
    private readonly SiteService _site;
    private readonly UserService _users;
    private readonly ThemeService _themes;

    public AdminIndexModel(PageService pages, MediaService media, MenuService menus, SiteService site, UserService users, ThemeService themes)
    {
        _pages = pages;
        _media = media;
        _menus = menus;
        _site = site;
        _users = users;
        _themes = themes;
    }

    public int PageCount { get; private set; }
    public int Published { get; private set; }
    public int Drafts { get; private set; }
    public int Restricted { get; private set; }
    public int MediaCount { get; private set; }
    public int MenuCount { get; private set; }
    public int UserCount { get; private set; }
    public string ThemeName { get; private set; } = "";
    public CmsPage? Home { get; private set; }
    public List<CmsPage> Recent { get; private set; } = new();
    public List<string> NextSteps { get; } = new();

    public async Task OnGetAsync()
    {
        var pages = await _pages.GetAllAsync();
        var site = await _site.GetAsync();
        PageCount = pages.Count;
        Published = pages.Count(p => p.IsPublished);
        Drafts = PageCount - Published;
        Restricted = pages.Count(p => p.VisibilityRole != CmsRoles.Public);
        MediaCount = (await _media.GetAllAsync()).Count;
        var menus = await _menus.GetAllAsync();
        MenuCount = menus.Count;
        UserCount = (await _users.GetAllAsync()).Count;
        ThemeName = _themes.Get(site.Theme)?.Name ?? site.Theme;
        Home = pages.FirstOrDefault(p => p.Id == site.HomePageId);
        Recent = pages.OrderByDescending(p => p.UpdatedAt).Take(6).ToList();

        if (PageCount == 0) NextSteps.Add("Erste Seite anlegen (Seiten → Neue Seite).");
        if (Home == null) NextSteps.Add("Eine Startseite festlegen (Einstellungen oder in den Seiteneinstellungen).");
        else if (!Home.IsPublished) NextSteps.Add($"Die Startseite «{Home.Title}» ist noch ein Entwurf.");
        if (MenuCount == 0) NextSteps.Add("Ein Menü anlegen und als Block «Menü» in die Kopfzeile setzen.");
        if (MenuCount > 0 && !(await HasMenuInHeader())) NextSteps.Add("Kein Menü in der Kopfzeile: unter «Kopf- und Fusszeile» einen Block «Menü» einfügen.");
    }

    private async Task<bool> HasMenuInHeader()
    {
        var layout = HttpContext.RequestServices.GetRequiredService<LayoutService>();
        var doc = await layout.GetAsync();
        return MasCMS.PageBuilder.Core.BlockWalker.All(doc.Header).Any(b => b.Type == "menu");
    }
}
