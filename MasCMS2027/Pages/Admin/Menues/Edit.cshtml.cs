using System.Text.Json;
using MasCMS2027.Infrastructure;
using MasCMS2027.Models;
using MasCMS2027.Services;
using Microsoft.AspNetCore.Mvc;

namespace MasCMS2027.Pages.Admin.Menues;

public class MenuesEditModel : AdminPageModel
{
    private readonly MenuService _menus;
    private readonly PageService _pages;

    public MenuesEditModel(MenuService menus, PageService pages)
    {
        _menus = menus;
        _pages = pages;
    }

    [BindProperty(SupportsGet = true)] public string Id { get; set; } = "";
    [BindProperty] public string Name { get; set; } = "";
    [BindProperty] public string Payload { get; set; } = "[]";

    /// <summary>JSON für menus.js: Einträge und Seitenauswahl.</summary>
    public string ConfigJson { get; private set; } = "{}";

    public async Task<IActionResult> OnGetAsync()
    {
        var menu = await _menus.GetAsync(Id);
        if (menu == null) return NotFound();
        Name = menu.Name;
        var pages = (await _pages.GetAllAsync())
            .Select(p => new { id = p.Id, title = p.Title + (p.IsPublished ? "" : " (Entwurf)") + (p.VisibilityRole == CmsRoles.Public ? "" : $" [{p.VisibilityRole}]") });
        // Standard-Encoder: maskiert < > & – sicher in einem <script>-Element.
        ConfigJson = JsonSerializer.Serialize(new { items = menu.Items, pages },
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        try
        {
            var pageIds = (await _pages.GetAllAsync()).Select(p => p.Id).ToHashSet();
            await _menus.SaveAsync(Id, Name, Payload, pageIds);
            return Done("Menü gespeichert.", null, new { id = Id });
        }
        catch (CmsValidationException ex) { return Failed(ex.Message, null, new { id = Id }); }
    }
}
