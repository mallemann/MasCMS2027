using System.Net;
using MasCMS2027.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MasCMS2027.Pages;

/// <summary>Fehlerseiten (404, 403, 500 …) im Stil der öffentlichen Website.</summary>
[AllowAnonymous]
[IgnoreAntiforgeryToken]
public class StatusModel : PageModel
{
    private readonly PublicPageBuilder _builder;

    public StatusModel(PublicPageBuilder builder) => _builder = builder;

    public PublicPageModel View { get; private set; } = null!;

    public Task<IActionResult> OnGetAsync(int code) => Build(code);
    public Task<IActionResult> OnPostAsync(int code) => Build(code);

    private async Task<IActionResult> Build(int code)
    {
        var (title, text) = code switch
        {
            404 => ("Seite nicht gefunden", "Diese Adresse gibt es nicht, oder die Seite ist noch nicht veröffentlicht."),
            403 => ("Kein Zugriff", "Für diese Seite fehlt Ihrem Konto die Berechtigung."),
            400 => ("Ungültige Anfrage", "Die Anfrage war unvollständig. Bitte laden Sie die Seite neu."),
            429 => ("Zu viele Anfragen", "Bitte warten Sie eine Minute und versuchen Sie es dann erneut."),
            >= 500 => ("Fehler", "Auf dem Server ist ein Fehler aufgetreten. Bitte versuchen Sie es später erneut."),
            _ => ("Hinweis", "Die Anfrage konnte nicht ausgeführt werden.")
        };
        var home = Url.Content("~/");
        var message = $"<h1 class=\"block block-heading\">{WebUtility.HtmlEncode(title)}</h1>" +
                      $"<p class=\"block-text\">{WebUtility.HtmlEncode(text)}</p>" +
                      $"<p><a class=\"btn btn-secondary\" href=\"{home}\">Zur Startseite</a></p>";
        Response.StatusCode = code is >= 400 and <= 599 ? code : 400;
        View = await _builder.BuildAsync(HttpContext, null, message: message, title: title);
        return Page();
    }
}
