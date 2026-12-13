using MasCMS.PageBuilder.Core;

namespace MasCMS.PageBuilder.Editor;

/// <summary>Modell für das Editor-Partial <c>/Views/Shared/MasBlocks/Editor/_Editor.cshtml</c>.</summary>
public sealed class EditorModel
{
    public required string Title { get; init; }
    public string StatusLabel { get; init; } = "";
    public string BackUrl { get; init; } = "";
    public string BackLabel { get; init; } = "Zurück";

    /// <summary>Optionaler Link auf die Einstellungen (Seite).</summary>
    public string SettingsUrl { get; init; } = "";

    /// <summary>JSON für editor.js, siehe <see cref="EditorConfigBuilder"/>.</summary>
    public required string ConfigJson { get; init; }

    public required IReadOnlyList<IBlockType> Types { get; init; }

    /// <summary>Frühere Fassungen; leer = kein Abschnitt.</summary>
    public IReadOnlyList<EditorVersion> Versions { get; init; } = Array.Empty<EditorVersion>();

    /// <summary>POST-Ziel zum Wiederherstellen (Feld "revision").</summary>
    public string RestoreUrl { get; init; } = "";

    /// <summary>
    /// Stylesheets für die Arbeitsfläche, bereits auf ".mpb-canvas" beschränkt (siehe <see cref="CssScoper"/>).
    /// Damit erscheinen die Blöcke im Theme der Website. Leer = neutrale Darstellung.
    /// </summary>
    public IReadOnlyList<string> CanvasStylesheets { get; init; } = Array.Empty<string>();
}

public sealed record EditorVersion(int Revision, DateTime UpdatedAt);

/// <summary>Auswahl für Felder der Art Media (Bilder) bzw. Video im Inspector. Kind: "image", "video" oder "file".</summary>
public sealed record EditorMediaOption(string Id, string Name, string Url, string Kind = "image");

/// <summary>Auswahl für Felder der Art Menu im Inspector.</summary>
public sealed record EditorMenuOption(string Id, string Name);
