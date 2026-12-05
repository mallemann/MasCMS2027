using MasCMS.PageBuilder.Core;
using MasCMS2027.Infrastructure;
using MasCMS2027.Models;
using MasCMS2027.Services;
using Microsoft.AspNetCore.Mvc;

namespace MasCMS2027.Pages.Admin.Menues;

public class MenuesIndexModel : AdminPageModel
{
    private readonly MenuService _menus;
    private readonly PageService _pages;
    private readonly LayoutService _layout;
    private readonly BlockRegistry _registry;

    public MenuesIndexModel(MenuService menus, PageService pages, LayoutService layout, BlockRegistry registry)
    {
        _menus = menus;
        _pages = pages;
        _layout = layout;
        _registry = registry;
    }

    public List<Menu> Items { get; private set; } = new();
    public Dictionary<string, int> Usage { get; } = new();

    [BindProperty] public string NewName { get; set; } = "";

    public async Task OnGetAsync()
    {
        Items = await _menus.GetAllAsync();
        var doc = await _layout.GetAsync();
        var all = (await _pages.GetAllAsync()).SelectMany(p => p.Blocks).Concat(doc.Header).Concat(doc.Footer);
        foreach (var id in BlockWalker.ReferencedIds(all, _registry, MasCMS.PageBuilder.Model.FieldKind.Menu))
            Usage[id] = Usage.GetValueOrDefault(id) + 1;
    }

    public async Task<IActionResult> OnPostCreateAsync()
    {
        try
        {
            var menu = await _menus.CreateAsync(NewName);
            Flash = $"Menü «{menu.Name}» angelegt.";
            return RedirectToPage("Edit", new { id = menu.Id });
        }
        catch (CmsValidationException ex) { return Failed(ex.Message); }
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id)
    {
        var menu = await _menus.GetAsync(id);
        if (menu == null) return Failed("Menü nicht gefunden.");
        await _menus.DeleteAsync(id);
        return Done($"Menü «{menu.Name}» gelöscht. Menü-Blöcke, die es zeigten, bleiben leer, bis Sie ein anderes Menü wählen.");
    }
}
