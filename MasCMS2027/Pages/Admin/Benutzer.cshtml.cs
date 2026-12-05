using MasCMS2027.Infrastructure;
using MasCMS2027.Models;
using MasCMS2027.Services;
using Microsoft.AspNetCore.Mvc;

namespace MasCMS2027.Pages.Admin;

public class BenutzerModel : AdminPageModel
{
    private readonly UserService _users;
    private readonly RoleService _roles;

    public BenutzerModel(UserService users, RoleService roles)
    {
        _users = users;
        _roles = roles;
    }

    public List<AppUser> Items { get; private set; } = new();
    public List<string> AllRoles { get; private set; } = new();

    /// <summary>Benutzer, der gerade bearbeitet wird (?edit=name), sonst null = Neuanlage.</summary>
    [BindProperty(SupportsGet = true)] public string? Edit { get; set; }
    public AppUser? Editing { get; private set; }

    [BindProperty] public string UserName { get; set; } = "";
    [BindProperty] public string Email { get; set; } = "";
    [BindProperty] public string? Password { get; set; }
    [BindProperty] public List<string> Roles { get; set; } = new();
    [BindProperty] public bool IsActive { get; set; } = true;

    public async Task OnGetAsync()
    {
        await LoadAsync();
        if (Editing != null)
        {
            UserName = Editing.UserName;
            Email = Editing.Email;
            Roles = Editing.Roles.ToList();
            IsActive = Editing.IsActive;
        }
        else
        {
            Roles = [CmsRoles.Member];
        }
    }

    private async Task LoadAsync()
    {
        Items = await _users.GetAllAsync();
        AllRoles = await _roles.GetNamesAsync();
        Editing = string.IsNullOrEmpty(Edit) ? null : Items.FirstOrDefault(u => u.UserName.Equals(Edit, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<IActionResult> OnPostSaveAsync()
    {
        var allRoles = await _roles.GetNamesAsync();
        var roles = Roles.Where(allRoles.Contains).ToList();
        try
        {
            if (string.IsNullOrEmpty(Edit))
            {
                await _users.CreateAsync(UserName, Email, Password ?? "", roles);
                return Done($"Benutzer «{UserName.Trim()}» angelegt.");
            }
            if (Edit.Equals(User.Identity?.Name, StringComparison.OrdinalIgnoreCase) && !roles.Contains(CmsRoles.Administrator))
                return Failed("Sie können sich selbst die Rolle Administrator nicht entziehen.", null, new { edit = Edit });
            await _users.UpdateAsync(Edit, Email, Password, roles, IsActive);
            return Done($"Benutzer «{Edit}» gespeichert. Geänderte Rollen gelten ab der nächsten Anmeldung.");
        }
        catch (CmsValidationException ex)
        {
            return Failed(ex.Message, null, string.IsNullOrEmpty(Edit) ? null : new { edit = Edit });
        }
    }

    public async Task<IActionResult> OnPostDeleteAsync(string name)
    {
        if (name.Equals(User.Identity?.Name, StringComparison.OrdinalIgnoreCase))
            return Failed("Sie können Ihr eigenes Konto nicht löschen.");
        try
        {
            await _users.DeleteAsync(name);
            return Done($"Benutzer «{name}» gelöscht.");
        }
        catch (CmsValidationException ex) { return Failed(ex.Message); }
    }
}
