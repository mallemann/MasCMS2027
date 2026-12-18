using System.Text;
using System.Text.RegularExpressions;
using MasCMS2027.Infrastructure;

namespace MasCMS2027.Services;

public sealed record ThemeVariable(string Key, string Label, string Group, string Type);

/// <summary>Eine Schrift im Theme-Editor: Anzeigename, CSS-Schriftstapel, Gruppe in der Auswahl.</summary>
public sealed record FontOption(string Label, string Stack, string Group);

/// <summary>Ein Theme. Mitgelieferte liegen unter Themes/{id}/, eigene unter App_Data/themes/{id}/.</summary>
public sealed class ThemeInfo
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public bool Builtin { get; set; }
    public string? Extends { get; set; }
    public Dictionary<string, string> Values { get; set; } = new();
    public string ExtraCss { get; set; } = "";
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>Dateiformat eines mitgelieferten Themes (theme.json, wie in der PHP-Version).</summary>
internal sealed class BuiltinThemeFile
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public Dictionary<string, string> Variables { get; set; } = new();
}

/// <summary>
/// Themes über CSS-Variablen (Port von ThemeRegistry.php). site.css liest die Variablen,
/// ein Theme setzt sie und darf ein kurzes style.css anhängen. Alle Werte werden gegen eine
/// feste Grammatik geprüft (Farbe, Schrift, Grösse, Zahl, Auswahl), bevor sie ins CSS gelangen.
/// </summary>
public partial class ThemeService
{
    public static readonly IReadOnlyList<ThemeVariable> Definitions =
    [
        new("color-bg", "Hintergrund", "Farben", "color"),
        new("color-surface", "Fläche", "Farben", "color"),
        new("color-text", "Text", "Farben", "color"),
        new("color-muted", "Gedämpfter Text", "Farben", "color"),
        new("color-accent", "Akzent", "Farben", "color"),
        new("color-accent-contrast", "Text auf Akzent", "Farben", "color"),
        new("color-border", "Linien", "Farben", "color"),
        new("color-header", "Kopfzeile", "Farben", "color"),
        new("color-footer", "Fusszeile", "Farben", "color"),
        new("color-footer-text", "Text in der Fusszeile", "Farben", "color"),
        new("font-body", "Fliesstext", "Schrift", "font"),
        new("font-heading", "Überschriften", "Schrift", "font"),
        new("font-size", "Grundgrösse", "Schrift", "size"),
        new("line-height", "Zeilenhöhe", "Schrift", "number"),
        new("heading-style", "Stil der Überschriften", "Schrift", "choice"),
        new("content-width", "Inhaltsbreite", "Abstände", "size"),
        new("radius", "Ecken", "Abstände", "size"),
        new("space", "Abstandseinheit", "Abstände", "size"),
        new("nav-tracking", "Laufweite Navigation", "Abstände", "size"),
        new("nav-transform", "Navigation", "Abstände", "choice"),
        new("shadow", "Schatten", "Abstände", "choice"),
    ];

    /// <summary>
    /// Schriften zur Auswahl im Theme-Editor: Systemschriften, die auf Windows, macOS und Mobilgeräten
    /// vorhanden sind (mit Ausweichschriften). Andere Schriften bleiben über «Eigene Schrift …» möglich.
    /// Die Stapel der mitgelieferten Themes stehen hier wörtlich, damit sie im Editor erkannt werden.
    /// </summary>
    public static readonly IReadOnlyList<FontOption> Fonts =
    [
        new("Segoe UI (System)", "Segoe UI, Helvetica Neue, sans-serif", "Ohne Serifen"),
        new("Segoe UI / Arial", "Segoe UI, Helvetica Neue, Arial, sans-serif", "Ohne Serifen"),
        new("Arial / Helvetica", "Arial, Helvetica, sans-serif", "Ohne Serifen"),
        new("Calibri", "Calibri, Carlito, Segoe UI, sans-serif", "Ohne Serifen"),
        new("Verdana", "Verdana, Geneva, sans-serif", "Ohne Serifen"),
        new("Tahoma", "Tahoma, Verdana, sans-serif", "Ohne Serifen"),
        new("Trebuchet MS", "Trebuchet MS, Helvetica, sans-serif", "Ohne Serifen"),
        new("Gill Sans", "Gill Sans, Gill Sans MT, Calibri, sans-serif", "Ohne Serifen"),
        new("Bahnschrift (technisch)", "Bahnschrift, DIN Alternate, Segoe UI, sans-serif", "Ohne Serifen"),
        new("Inter / Segoe UI", "Inter, Segoe UI, Helvetica Neue, Arial, sans-serif", "Ohne Serifen"),
        new("Georgia", "Georgia, Iowan Old Style, serif", "Mit Serifen"),
        new("Palatino", "Palatino Linotype, Palatino, Book Antiqua, Georgia, serif", "Mit Serifen"),
        new("Cambria", "Cambria, Georgia, serif", "Mit Serifen"),
        new("Garamond", "Garamond, Baskerville, Georgia, serif", "Mit Serifen"),
        new("Times New Roman", "Times New Roman, Times, serif", "Mit Serifen"),
        new("Consolas", "Consolas, Cascadia Mono, Menlo, monospace", "Festbreite"),
        new("Courier New", "Courier New, Courier, monospace", "Festbreite"),
    ];

    /// <summary>Gehört der Wert zu einer Schrift der Liste? Vergleich ohne Leerzeichen und Gross/klein.</summary>
    public static FontOption? FindFont(string value)
    {
        static string Norm(string s) => new string(s.Where(c => !char.IsWhiteSpace(c) && c != '"' && c != '\'').ToArray()).ToLowerInvariant();
        var key = Norm(value ?? "");
        return Fonts.FirstOrDefault(f => Norm(f.Stack) == key);
    }

    public static readonly IReadOnlyDictionary<string, string[]> Choices = new Dictionary<string, string[]>
    {
        ["heading-style"] = ["normal", "italic"],
        ["nav-transform"] = ["none", "uppercase"],
        ["shadow"] = ["none", "soft", "sharp"],
    };

    private static readonly Dictionary<string, string> Shadows = new()
    {
        ["none"] = "none",
        ["soft"] = "0 16px 40px rgba(28, 25, 23, 0.08)",
        ["sharp"] = "5px 5px 0 rgba(28, 25, 23, 0.9)",
    };

    private readonly CmsPaths _paths;

    public ThemeService(CmsPaths paths) => _paths = paths;

    // ── Lesen ─────────────────────────────────────────────────────────────────

    public List<ThemeInfo> GetAll()
    {
        var result = new List<ThemeInfo>();
        result.AddRange(BuiltinIds().Select(Get).OfType<ThemeInfo>());
        result.AddRange(CustomIds().Select(Get).OfType<ThemeInfo>());
        return result;
    }

    public ThemeInfo? Get(string id)
    {
        if (!ValidId(id)) return null;
        if (IsBuiltin(id))
        {
            var file = JsonFile.Read<BuiltinThemeFile>(Path.Combine(_paths.ThemesDir, id, "theme.json"));
            if (file == null) return null;
            return new ThemeInfo
            {
                Id = id, Name = file.Name, Description = file.Description, Builtin = true,
                Values = Clean(file.Variables)
            };
        }
        var custom = JsonFile.Read<ThemeInfo>(Path.Combine(_paths.CustomThemesDir, id, "theme.json"));
        if (custom == null) return null;
        custom.Id = id;
        custom.Builtin = false;
        return custom;
    }

    public bool IsBuiltin(string id) => ValidId(id) && System.IO.File.Exists(Path.Combine(_paths.ThemesDir, id, "theme.json"));

    /// <summary>Alle Variablen eines Themes, inklusive Werte aus dem Basis-Theme und Rückfallwerten.</summary>
    public Dictionary<string, string> ResolvedValues(string id)
    {
        var theme = Get(id);
        var baseId = id;
        var overlay = new Dictionary<string, string>();
        if (theme is { Builtin: false })
        {
            baseId = theme.Extends is { } ext && IsBuiltin(ext) ? ext : "klar";
            overlay = theme.Values;
        }
        var values = Get(baseId)?.Values ?? new Dictionary<string, string>();
        foreach (var (key, value) in overlay)
        {
            var clean = Sanitize(key, value);
            if (clean != null) values[key] = clean;
        }
        foreach (var def in Definitions)
            values.TryAdd(def.Key, Fallback(def.Key));
        return values;
    }

    /// <summary>Das CSS für /theme.css: Variablen, Eigenheiten des Basis-Themes, eigenes CSS des Themes und der Website.</summary>
    public string Stylesheet(string id, string siteCss)
    {
        var theme = Get(id) ?? Get("klar");
        id = theme?.Id ?? "klar";
        var baseId = id;
        var extra = "";
        if (theme is { Builtin: false })
        {
            baseId = theme.Extends is { } ext && IsBuiltin(ext) ? ext : "klar";
            extra = theme.ExtraCss ?? "";
        }

        var sb = new StringBuilder();
        sb.AppendLine(":root {");
        var values = ResolvedValues(id);
        foreach (var def in Definitions)
        {
            var value = values.GetValueOrDefault(def.Key, Fallback(def.Key));
            if (def.Key == "shadow") value = Shadows.GetValueOrDefault(value, Shadows["soft"]);
            sb.Append("  --").Append(def.Key).Append(": ").Append(value).AppendLine(";");
        }
        sb.AppendLine("}");

        var signature = Path.Combine(_paths.ThemesDir, baseId, "style.css");
        if (System.IO.File.Exists(signature)) sb.AppendLine(System.IO.File.ReadAllText(signature));
        sb.AppendLine(SafeCss(extra));
        sb.AppendLine(SafeCss(siteCss));
        return sb.ToString();
    }

    public Dictionary<string, string> Swatches(string id)
    {
        var v = ResolvedValues(id);
        return new[] { "color-bg", "color-header", "color-text", "color-accent", "color-footer" }
            .ToDictionary(k => k, k => v.GetValueOrDefault(k, "#cccccc"));
    }

    // ── Schreiben ─────────────────────────────────────────────────────────────

    public async Task<ThemeInfo> CreateAsync(string name, string extends, IDictionary<string, string> values, string extraCss)
    {
        name = Limit((name ?? "").Trim(), 80);
        if (name.Length == 0) throw new CmsValidationException("Das Theme braucht einen Namen.");
        if (!IsBuiltin(extends)) throw new CmsValidationException("Ein eigenes Theme muss von einem mitgelieferten Theme ausgehen.");

        var resolved = ResolvedValues(extends);
        var clean = new Dictionary<string, string>();
        foreach (var def in Definitions)
        {
            var incoming = values.TryGetValue(def.Key, out var v) ? v : resolved[def.Key];
            clean[def.Key] = Sanitize(def.Key, incoming) ?? resolved[def.Key];
        }
        var theme = new ThemeInfo
        {
            Id = UniqueId(Slug.From(name)),
            Name = name,
            Description = $"Abgeleitet von {Get(extends)?.Name ?? extends}.",
            Extends = extends,
            Values = clean,
            ExtraCss = SafeCss(extraCss ?? ""),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        await WriteAsync(theme);
        return theme;
    }

    public async Task<ThemeInfo> UpdateAsync(string id, string name, IDictionary<string, string> values, string extraCss)
    {
        var theme = Get(id);
        if (theme == null || theme.Builtin)
            throw new CmsValidationException("Mitgelieferte Themes können nicht überschrieben werden. Legen Sie ein eigenes an.");
        name = Limit((name ?? "").Trim(), 80);
        if (name.Length == 0) throw new CmsValidationException("Das Theme braucht einen Namen.");

        var current = ResolvedValues(id);
        var clean = new Dictionary<string, string>();
        foreach (var def in Definitions)
        {
            var incoming = values.TryGetValue(def.Key, out var v) ? v : current[def.Key];
            clean[def.Key] = Sanitize(def.Key, incoming) ?? current[def.Key];
        }
        theme.Name = name;
        theme.Values = clean;
        theme.ExtraCss = SafeCss(extraCss ?? "");
        theme.UpdatedAt = DateTime.UtcNow;
        await WriteAsync(theme);
        return theme;
    }

    public void Delete(string id)
    {
        if (!ValidId(id) || IsBuiltin(id)) throw new CmsValidationException("Dieses Theme kann nicht gelöscht werden.");
        var dir = Path.Combine(_paths.CustomThemesDir, id);
        var file = Path.Combine(dir, "theme.json");
        if (System.IO.File.Exists(file)) System.IO.File.Delete(file);
        if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
    }

    // ── Prüfung ───────────────────────────────────────────────────────────────

    public static string? Sanitize(string key, string? value)
    {
        var def = Definitions.FirstOrDefault(d => d.Key == key);
        if (def == null || value == null) return null;
        value = value.Trim();
        return def.Type switch
        {
            "color" => ColorPattern().IsMatch(value) ? value.ToLowerInvariant() : null,
            "font" => FontPattern().IsMatch(value) && value.Length <= 160 ? value : null,
            "size" => SizePattern().IsMatch(value) ? value : null,
            "number" => NumberPattern().IsMatch(value) ? value : null,
            "choice" => Choices.TryGetValue(key, out var allowed) && allowed.Contains(value) ? value : null,
            _ => null
        };
    }

    private static Dictionary<string, string> Clean(Dictionary<string, string> raw)
    {
        var values = new Dictionary<string, string>();
        foreach (var def in Definitions)
            values[def.Key] = Sanitize(def.Key, raw.GetValueOrDefault(def.Key)) ?? Fallback(def.Key);
        return values;
    }

    private static string Fallback(string key) => Definitions.First(d => d.Key == key).Type switch
    {
        "color" => "#222222",
        "font" => "sans-serif",
        "size" => "1rem",
        "number" => "1.5",
        "choice" => Choices[key][0],
        _ => ""
    };

    /// <summary>Freies CSS: keine Nullzeichen, kein Ausbruch aus einem style-Element, Länge begrenzt.</summary>
    public static string SafeCss(string css)
    {
        css = (css ?? "").Replace("\0", "");
        css = Regex.Replace(css, "</style", "", RegexOptions.IgnoreCase);
        return Limit(css, 100_000);
    }

    private IEnumerable<string> BuiltinIds()
        => Directory.Exists(_paths.ThemesDir)
            ? Directory.GetDirectories(_paths.ThemesDir).Select(Path.GetFileName).OfType<string>()
                .Where(id => ValidId(id) && System.IO.File.Exists(Path.Combine(_paths.ThemesDir, id, "theme.json")))
                .OrderBy(id => id)
            : Enumerable.Empty<string>();

    private IEnumerable<string> CustomIds()
        => Directory.Exists(_paths.CustomThemesDir)
            ? Directory.GetDirectories(_paths.CustomThemesDir).Select(Path.GetFileName).OfType<string>()
                .Where(id => ValidId(id) && !IsBuiltin(id) && System.IO.File.Exists(Path.Combine(_paths.CustomThemesDir, id, "theme.json")))
                .OrderBy(id => id)
            : Enumerable.Empty<string>();

    private async Task WriteAsync(ThemeInfo theme)
        => await JsonFile.WriteAsync(Path.Combine(_paths.CustomThemesDir, theme.Id, "theme.json"), theme);

    private string UniqueId(string baseId)
    {
        if (baseId is "" or "seite") baseId = "theme";
        var id = baseId;
        var n = 2;
        while (IsBuiltin(id) || System.IO.File.Exists(Path.Combine(_paths.CustomThemesDir, id, "theme.json")))
            id = $"{baseId}-{n++}";
        return id;
    }

    private static bool ValidId(string? id) => !string.IsNullOrEmpty(id) && IdPattern().IsMatch(id);
    private static string Limit(string s, int max) => s.Length <= max ? s : s[..max];

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,60}$")] private static partial Regex IdPattern();
    [GeneratedRegex("^#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{6})$")] private static partial Regex ColorPattern();
    [GeneratedRegex(@"^[A-Za-z0-9 ,""'\-]+$")] private static partial Regex FontPattern();
    [GeneratedRegex(@"^(?:0|[0-9]+(?:\.[0-9]+)?)(px|rem|em|%)$")] private static partial Regex SizePattern();
    [GeneratedRegex(@"^[0-9]+(?:\.[0-9]+)?$")] private static partial Regex NumberPattern();
}
