using MasCMS2027.Infrastructure;
using MasCMS2027.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace MasCMS2027.Pages.Account;

[Authorize]
[EnableRateLimiting("auth")]
public class ChangePasswordModel : PageModel
{
    private readonly UserService _users;

    public ChangePasswordModel(UserService users) => _users = users;

    [BindProperty] public string Current { get; set; } = "";
    [BindProperty] public string NewPassword { get; set; } = "";
    [BindProperty] public string Confirm { get; set; } = "";

    public string? Error { get; private set; }
    public string? Success { get; private set; }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        if (NewPassword != Confirm) { Error = "Die neuen Passwörter stimmen nicht überein."; return Page(); }
        try
        {
            if (!await _users.ChangePasswordAsync(User.Identity!.Name!, Current, NewPassword))
            {
                Error = "Das bisherige Passwort stimmt nicht.";
                return Page();
            }
        }
        catch (CmsValidationException ex)
        {
            Error = ex.Message;
            return Page();
        }
        Success = "Das Passwort ist geändert.";
        Current = NewPassword = Confirm = "";
        return Page();
    }
}
