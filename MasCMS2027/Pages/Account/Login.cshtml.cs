using MasCMS2027.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace MasCMS2027.Pages.Account;

[AllowAnonymous]
[EnableRateLimiting("auth")]   // Brute-Force-Schutz: max. 10 Requests/Minute pro IP
public class LoginModel : PageModel
{
    private readonly UserService _users;

    public LoginModel(UserService users) => _users = users;

    [BindProperty] public string UserName { get; set; } = "";
    [BindProperty] public string Password { get; set; } = "";
    [BindProperty] public bool RememberMe { get; set; }
    [BindProperty(SupportsGet = true)] public string? ReturnUrl { get; set; }

    public string ErrorMessage { get; set; } = "";

    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated == true) return Redirect(Target(PageAccess.CanManage(User)));
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var login = await _users.ValidateAsync(UserName, Password);
        if (login.Status == LoginStatus.LockedOut)
        {
            ErrorMessage = "Konto vorübergehend gesperrt (zu viele Fehlversuche). Bitte in etwa 15 Minuten erneut versuchen.";
            return Page();
        }
        if (login.Status != LoginStatus.Success || login.User == null)
        {
            ErrorMessage = "Benutzername oder Passwort ungültig.";
            return Page();
        }

        var props = new AuthenticationProperties
        {
            IsPersistent = RememberMe,
            ExpiresUtc = RememberMe ? DateTimeOffset.UtcNow.AddDays(30) : null
        };
        await HttpContext.SignInAsync(UserService.AuthScheme, _users.BuildPrincipal(login.User), props);
        return Redirect(Target(login.User.Roles.Contains(Models.CmsRoles.Administrator)));
    }

    /// <summary>Nur lokale Rücksprünge. Ohne Ziel: Administratoren in die Verwaltung, alle anderen auf die Website.</summary>
    private string Target(bool isAdmin)
    {
        if (!string.IsNullOrEmpty(ReturnUrl) && Url.IsLocalUrl(ReturnUrl)) return ReturnUrl;
        return Url.Content(isAdmin ? "~/Admin" : "~/");
    }
}
