using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MasCMS2027.Pages;

/// <summary>Basis für Verwaltungsseiten: Meldungen über TempData (Post-Redirect-Get).</summary>
public abstract class AdminPageModel : PageModel
{
    [TempData] public string? Flash { get; set; }
    [TempData] public string? FlashError { get; set; }

    protected IActionResult Done(string message, string? page = null, object? routeValues = null)
    {
        Flash = message;
        return page == null ? RedirectToPage(routeValues) : RedirectToPage(page, routeValues);
    }

    protected IActionResult Failed(string message, string? page = null, object? routeValues = null)
    {
        FlashError = message;
        return page == null ? RedirectToPage(routeValues) : RedirectToPage(page, routeValues);
    }
}
