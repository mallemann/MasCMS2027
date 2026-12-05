using MasCMS2027.Infrastructure;
using MasCMS2027.Models;
using MasCMS2027.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace MasCMS2027.Pages.Setup;

/// <summary>
/// Ersteinrichtung: Website-Name, erstes Administratorkonto, optional Beispielinhalt.
/// Nur erreichbar, solange App_Data/setup-complete fehlt. Es gibt kein Standardpasswort.
/// </summary>
[AllowAnonymous]
[EnableRateLimiting("auth")]
public class SetupIndexModel : PageModel
{
    private readonly CmsPaths _paths;
    private readonly UserService _users;
    private readonly RoleService _roles;
    private readonly SiteService _site;
    private readonly DemoContent _demo;

    public SetupIndexModel(CmsPaths paths, UserService users, RoleService roles, SiteService site, DemoContent demo)
    {
        _paths = paths;
        _users = users;
        _roles = roles;
        _site = site;
        _demo = demo;
    }

    [BindProperty] public string SiteName { get; set; } = "";
    [BindProperty] public string AdminUser { get; set; } = "admin";
    [BindProperty] public string AdminEmail { get; set; } = "";
    [BindProperty] public string AdminPw { get; set; } = "";
    [BindProperty] public string AdminPwConf { get; set; } = "";
    [BindProperty] public bool LoadDemo { get; set; }

    public string? Error { get; private set; }

    public IActionResult OnGet()
    {
        if (System.IO.File.Exists(_paths.SetupFlag)) return RedirectToPage("/Account/Login");
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (System.IO.File.Exists(_paths.SetupFlag)) return RedirectToPage("/Account/Login");

        SiteName = (SiteName ?? "").Trim();
        AdminUser = (AdminUser ?? "").Trim();
        if (SiteName.Length == 0) { Error = "Bitte einen Namen für die Website eintragen."; return Page(); }
        if (AdminPw != AdminPwConf) { Error = "Die Passwörter stimmen nicht überein."; return Page(); }
        if (await _users.AnyAsync())
        {
            Error = "Es gibt bereits Benutzer (users.json). Ersteinrichtung abgebrochen, damit nichts überschrieben wird.";
            return Page();
        }

        try
        {
            await _roles.GetAllAsync(); // legt roles.json mit den Standardrollen an
            await _users.CreateAsync(AdminUser, AdminEmail, AdminPw, [CmsRoles.Administrator, CmsRoles.Member]);

            if (LoadDemo)
            {
                await _demo.InstallAsync(SiteName);
            }
            else
            {
                var site = await _site.GetCopyAsync();
                site.Name = SiteName;
                await _site.SaveAsync(site);
            }
        }
        catch (CmsValidationException ex)
        {
            Error = ex.Message;
            return Page();
        }

        await System.IO.File.WriteAllTextAsync(_paths.SetupFlag, DateTime.UtcNow.ToString("o"));

        // Direkt anmelden, damit es ohne Umweg in die Verwaltung geht.
        var user = await _users.GetByNameAsync(AdminUser);
        if (user != null)
            await HttpContext.SignInAsync(UserService.AuthScheme, _users.BuildPrincipal(user));

        TempData["Flash"] = LoadDemo
            ? "Eingerichtet. Die Beispielwebsite «Bergatelier» ist geladen."
            : "Eingerichtet. Legen Sie jetzt die erste Seite an.";
        return Redirect(Url.Content("~/Admin"));
    }
}
