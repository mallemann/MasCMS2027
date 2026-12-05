using MasCMS.PageBuilder.Core;
using MasCMS.PageBuilder.Editor;
using MasCMS2027.Infrastructure;
using MasCMS2027.Services;
using Microsoft.AspNetCore.Mvc;

namespace MasCMS2027.Pages.Admin.Seiten;

/// <summary>Pagebuilder für eine Seite. Speichern und Vorschau laufen als JSON-POST (Antiforgery im Header).</summary>
public class SeitenBuilderModel : AdminPageModel
{
    private readonly PageService _pages;
    private readonly EditorSupport _editor;
    private readonly PreviewStore _previews;

    public SeitenBuilderModel(PageService pages, EditorSupport editor, PreviewStore previews)
    {
        _pages = pages;
        _editor = editor;
        _previews = previews;
    }

    [BindProperty(SupportsGet = true)] public string Id { get; set; } = "";

    public EditorModel Editor { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync()
    {
        var page = await _pages.GetAsync(Id);
        if (page == null) return NotFound();

        var pathBase = Request.PathBase.Value ?? "";
        var versions = await _pages.GetVersionsAsync(Id);
        Editor = new EditorModel
        {
            Title = page.Title,
            StatusLabel = (page.IsPublished ? "Veröffentlicht" : "Entwurf") +
                          (page.VisibilityRole == Models.CmsRoles.Public ? "" : " · Rolle " + page.VisibilityRole),
            BackUrl = Url.Content("~/Admin/Seiten"),
            BackLabel = "Seiten",
            SettingsUrl = Url.Content("~/Admin/Seiten/Edit?id=" + page.Id),
            Types = _editor.Types,
            ConfigJson = await _editor.BuildConfigAsync(page.Blocks, page.Revision,
                Url.Page("Builder", "Save", new { id = page.Id })!,
                Url.Page("Builder", "Preview", new { id = page.Id })!, pathBase),
            Versions = versions.Take(20).Select(v => new EditorVersion(v.Revision, v.UpdatedAt)).ToList(),
            RestoreUrl = Url.Page("Builder", "Restore", new { id = page.Id })!,
            CanvasStylesheets = [Url.Content("~/Admin/editor-canvas.css")]
        };
        return Page();
    }

    public async Task<IActionResult> OnPostSaveAsync()
    {
        try
        {
            var (revision, blocks) = await _editor.ReadAsync(Request);
            var page = await _pages.SaveBlocksAsync(Id, revision, blocks);
            return EditorSupport.Json(new { revision = page.Revision, blocks = page.Blocks });
        }
        catch (BlockValidationException ex) { return EditorSupport.Error(ex.Message, 422); }
        catch (CmsValidationException ex) { return EditorSupport.Error(ex.Message, 422); }
        catch (CmsConflictException ex) { return EditorSupport.Error(ex.Message, 409); }
    }

    public async Task<IActionResult> OnPostPreviewAsync()
    {
        if (await _pages.GetAsync(Id) == null) return EditorSupport.Error("Seite nicht gefunden.", 404);
        try
        {
            var (_, blocks) = await _editor.ReadAsync(Request);
            var key = _previews.Put(new PreviewDraft(User.Identity!.Name!, "page", Id, blocks));
            return EditorSupport.Json(new { url = Url.Page("/Admin/Preview", new { key }) });
        }
        catch (BlockValidationException ex) { return EditorSupport.Error(ex.Message, 422); }
    }

    public async Task<IActionResult> OnPostRestoreAsync(int revision)
    {
        try
        {
            await _pages.RestoreAsync(Id, revision);
            return Done($"Fassung {revision} wiederhergestellt. Der vorige Stand ist ebenfalls gesichert.", null, new { id = Id });
        }
        catch (CmsValidationException ex) { return Failed(ex.Message, null, new { id = Id }); }
        catch (CmsConflictException ex) { return Failed(ex.Message, null, new { id = Id }); }
    }
}
