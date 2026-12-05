using MasCMS2027.Infrastructure;
using MasCMS2027.Services;
using Microsoft.AspNetCore.Mvc;

namespace MasCMS2027.Pages.Admin.Themes;

/// <summary>Eigenes Theme anlegen (?extends=klar) oder bearbeiten (?id=mein-theme).</summary>
public class ThemesEditModel : AdminPageModel
{
    private readonly ThemeService _themes;

    public ThemesEditModel(ThemeService themes) => _themes = themes;

    [BindProperty(SupportsGet = true)] public string? Id { get; set; }
    [BindProperty(SupportsGet = true)] public string? Extends { get; set; }
    [BindProperty] public string Name { get; set; } = "";
    [BindProperty] public Dictionary<string, string> Values { get; set; } = new();
    [BindProperty] public string ExtraCss { get; set; } = "";

    public string BaseName { get; private set; } = "";
    public bool IsNew => string.IsNullOrEmpty(Id);
    public string? Error { get; private set; }

    public IActionResult OnGet()
    {
        if (!IsNew)
        {
            var theme = _themes.Get(Id!);
            if (theme == null || theme.Builtin) return NotFound();
            Name = theme.Name;
            Extends = theme.Extends;
            Values = _themes.ResolvedValues(theme.Id);
            ExtraCss = theme.ExtraCss;
        }
        else
        {
            var baseTheme = _themes.Get(Extends ?? "");
            if (baseTheme == null || !baseTheme.Builtin) return NotFound();
            Name = baseTheme.Name + " (eigen)";
            Values = _themes.ResolvedValues(baseTheme.Id);
        }
        BaseName = _themes.Get(Extends ?? "klar")?.Name ?? Extends ?? "";
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        try
        {
            if (IsNew)
            {
                var theme = await _themes.CreateAsync(Name, Extends ?? "", Values, ExtraCss);
                Flash = $"Theme «{theme.Name}» angelegt. Aktivieren Sie es in der Übersicht.";
                return RedirectToPage("Edit", new { id = theme.Id });
            }
            await _themes.UpdateAsync(Id!, Name, Values, ExtraCss);
            return Done("Theme gespeichert.", null, new { id = Id });
        }
        catch (CmsValidationException ex)
        {
            Error = ex.Message;
            BaseName = _themes.Get(Extends ?? "klar")?.Name ?? "";
            return Page();
        }
    }
}
