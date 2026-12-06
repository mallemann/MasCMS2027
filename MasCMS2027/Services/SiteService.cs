using MasCMS2027.Infrastructure;
using MasCMS2027.Models;

namespace MasCMS2027.Services;

/// <summary>Website-Einstellungen in site.json.</summary>
public class SiteService
{
    private readonly string _file;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private SiteConfig? _cache;

    public SiteService(CmsPaths paths) => _file = paths.File("site.json");

    public async Task<SiteConfig> GetAsync()
    {
        if (_cache != null) return _cache;
        await _lock.WaitAsync();
        try
        {
            _cache ??= JsonFile.Read<SiteConfig>(_file) ?? new SiteConfig();
            return _cache;
        }
        finally { _lock.Release(); }
    }

    /// <summary>Eine unabhängige Kopie zum Bearbeiten (der Cache bleibt unverändert, bis gespeichert ist).</summary>
    public async Task<SiteConfig> GetCopyAsync()
    {
        var current = await GetAsync();
        return System.Text.Json.JsonSerializer.Deserialize<SiteConfig>(
            System.Text.Json.JsonSerializer.Serialize(current, JsonFile.Options), JsonFile.Options)!;
    }

    public async Task SaveAsync(SiteConfig config)
    {
        config.Name = Limit(config.Name.Trim(), 120);
        if (config.Name.Length == 0) throw new CmsValidationException("Die Website braucht einen Namen.");
        config.Tagline = Limit((config.Tagline ?? "").Trim(), 200);
        config.LoginButton = config.LoginButton == "off" ? "off" : "header";
        config.ExtraCss = Limit(config.ExtraCss ?? "", 100_000);
        config.MaxUploadMb = Math.Clamp(config.MaxUploadMb, 1, 50);
        config.PrimaryUrl = SiteUrls.NormalizePrimaryUrl(config.PrimaryUrl);
        config.TrackerScriptUrl = SiteUrls.NormalizeTrackerScriptUrl(config.TrackerScriptUrl);
        config.TrackerSiteId = SiteUrls.NormalizeTrackerSiteId(config.TrackerSiteId);
        // Über den Text-Weg prüfen, damit auch direkt gesetzte Listen dieselben Regeln durchlaufen.
        config.Redirects = SiteUrls.ParseRedirects(SiteUrls.FormatRedirects(config.Redirects ?? new()));
        config.UpdatedAt = DateTime.UtcNow;

        await _lock.WaitAsync();
        try
        {
            await JsonFile.WriteAsync(_file, config);
            _cache = config;
        }
        finally { _lock.Release(); }
    }

    private static string Limit(string s, int max) => s.Length <= max ? s : s[..max];
}
