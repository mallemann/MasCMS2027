using MasCMS2027.Infrastructure;
using MasCMS2027.Models;
using MasCMS2027.Services;
using Microsoft.AspNetCore.Mvc;

namespace MasCMS2027.Pages.Admin;

public class RollenModel : AdminPageModel
{
    private readonly RoleService _roles;
    private readonly UserService _users;
    private readonly PageService _pages;

    public RollenModel(RoleService roles, UserService users, PageService pages)
    {
        _roles = roles;
        _users = users;
        _pages = pages;
    }

    public List<Role> Items { get; private set; } = new();
    public Dictionary<string, int> UserCount { get; } = new();
    public Dictionary<string, int> PageCount { get; } = new();

    [BindProperty] public string NewName { get; set; } = "";
    [BindProperty] public string NewDescription { get; set; } = "";

    public async Task OnGetAsync()
    {
        Items = await _roles.GetAllAsync();
        var users = await _users.GetAllAsync();
        var pages = await _pages.GetAllAsync();
        foreach (var r in Items)
        {
            UserCount[r.Name] = users.Count(u => u.Roles.Contains(r.Name));
            PageCount[r.Name] = pages.Count(p => p.VisibilityRole == r.Name);
        }
    }

    public async Task<IActionResult> OnPostCreateAsync()
    {
        try
        {
            await _roles.CreateAsync(NewName, NewDescription, 50);
            return Done($"Rolle «{NewName.Trim()}» angelegt.");
        }
        catch (CmsValidationException ex) { return Failed(ex.Message); }
    }

    public async Task<IActionResult> OnPostDeleteAsync(string name)
    {
        var pages = await _pages.GetAllAsync();
        var used = pages.Where(p => p.VisibilityRole == name).Select(p => p.Title).ToList();
        if (used.Count > 0)
            return Failed($"Die Rolle «{name}» schützt noch Seiten ({string.Join(", ", used)}). Ändern Sie dort zuerst die Sichtbarkeit.");
        try
        {
            await _roles.DeleteAsync(name);
            await _users.RemoveRoleAsync(name);
            return Done($"Rolle «{name}» gelöscht.");
        }
        catch (CmsValidationException ex) { return Failed(ex.Message); }
    }
}
