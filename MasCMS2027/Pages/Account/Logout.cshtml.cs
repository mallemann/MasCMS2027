using MasCMS2027.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MasCMS2027.Pages.Account;

/// <summary>Abmelden nur per POST mit Antiforgery-Token. GET führt zur Startseite.</summary>
[AllowAnonymous]
public class LogoutModel : PageModel
{
    public IActionResult OnGet() => Redirect(Url.Content("~/"));

    public async Task<IActionResult> OnPostAsync()
    {
        await HttpContext.SignOutAsync(UserService.AuthScheme);
        return Redirect(Url.Content("~/"));
    }
}
