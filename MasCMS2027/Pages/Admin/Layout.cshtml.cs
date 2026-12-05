using MasCMS.PageBuilder.Core;
using MasCMS.PageBuilder.Editor;
using MasCMS2027.Infrastructure;
using MasCMS2027.Services;
using Microsoft.AspNetCore.Mvc;

namespace MasCMS2027.Pages.Admin;

/// <summary>Kopf- und Fusszeile im selben Editor wie Seiten. Gilt für alle Seiten.</summary>
public class LayoutModel : AdminPageModel
{
    private readonly LayoutService _layout;
    private readonly EditorSupport _editor;
    private readonly PreviewStore _previews;

    public LayoutModel(LayoutService layout, EditorSupport editor, PreviewStore previews)
    {
        _layout = layout;
        _editor = editor;
        _previews = previews;
    }

    /// <summary>"header" oder "footer".</summary>
    [BindProperty(SupportsGet = true)] public string Area { get; set; } = "header";

    public EditorModel Editor { get; private set; } = null!;

    private string CleanArea => Area == "footer" ? "footer" : "header";

    public async Task<IActionResult> OnGetAsync()
    {
        Area = CleanArea;
        var doc = await _layout.GetAsync();
        var blocks = Area == "header" ? doc.Header : doc.Footer;
        var pathBase = Request.PathBase.Value ?? "";
        Editor = new EditorModel
        {
            Title = Area == "header" ? "Kopfzeile" : "Fusszeile",
            StatusLabel = "gilt für alle Seiten",
            BackUrl = Url.Content("~/Admin"),
            BackLabel = "Übersicht",
            Types = _editor.Types,
            ConfigJson = await _editor.BuildConfigAsync(blocks, doc.Revision,
                Url.Page("Layout", "Save", new { area = Area })!,
                Url.Page("Layout", "Preview", new { area = Area })!, pathBase),
            CanvasStylesheets = [Url.Content("~/Admin/editor-canvas.css")]
        };
        return Page();
    }

    public async Task<IActionResult> OnPostSaveAsync()
    {
        try
        {
            var (revision, blocks) = await _editor.ReadAsync(Request);
            var doc = await _layout.SaveAreaAsync(CleanArea, revision, blocks);
            return EditorSupport.Json(new { revision = doc.Revision, blocks = CleanArea == "header" ? doc.Header : doc.Footer });
        }
        catch (BlockValidationException ex) { return EditorSupport.Error(ex.Message, 422); }
        catch (CmsConflictException ex) { return EditorSupport.Error(ex.Message, 409); }
    }

    public async Task<IActionResult> OnPostPreviewAsync()
    {
        try
        {
            var (_, blocks) = await _editor.ReadAsync(Request);
            var key = _previews.Put(new PreviewDraft(User.Identity!.Name!, CleanArea, "", blocks));
            return EditorSupport.Json(new { url = Url.Page("/Admin/Preview", new { key }) });
        }
        catch (BlockValidationException ex) { return EditorSupport.Error(ex.Message, 422); }
    }
}
