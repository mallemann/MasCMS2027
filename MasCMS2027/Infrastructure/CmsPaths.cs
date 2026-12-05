namespace MasCMS2027.Infrastructure;

/// <summary>
/// Ablageorte. Standard: App_Data im Projekt- bzw. Publish-Ordner (wie MyCMS2026).
/// Mit "MasCMS:DataPath" in der Konfiguration (oder Umgebungsvariable MasCMS__DataPath)
/// kann der Datenordner ausserhalb des App-Ordners liegen.
/// </summary>
public sealed class CmsPaths
{
    public CmsPaths(string dataDir, string themesDir)
    {
        DataDir = Path.GetFullPath(dataDir);
        ThemesDir = Path.GetFullPath(themesDir);
        Directory.CreateDirectory(DataDir);
    }

    public string DataDir { get; }

    /// <summary>Mitgelieferte Themes (nur lesen).</summary>
    public string ThemesDir { get; }

    public string PagesDir => Path.Combine(DataDir, "pages");
    public string UploadsDir => Path.Combine(DataDir, "uploads");
    public string BackupsDir => Path.Combine(DataDir, "backups");
    public string CustomThemesDir => Path.Combine(DataDir, "themes");
    public string KeysDir => Path.Combine(DataDir, "DataProtection-Keys");
    public string SetupFlag => Path.Combine(DataDir, "setup-complete");

    public string File(string name) => Path.Combine(DataDir, name);

    public static CmsPaths FromConfiguration(IConfiguration config, IWebHostEnvironment env)
    {
        var configured = config["MasCMS:DataPath"];
        var dataDir = string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(env.ContentRootPath, "App_Data")
            : Path.IsPathRooted(configured) ? configured : Path.Combine(env.ContentRootPath, configured);
        return new CmsPaths(dataDir, Path.Combine(env.ContentRootPath, "Themes"));
    }
}
