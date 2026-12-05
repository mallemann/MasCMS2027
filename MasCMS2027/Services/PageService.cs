using MasCMS.PageBuilder.Core;
using MasCMS.PageBuilder.Model;
using MasCMS2027.Infrastructure;
using MasCMS2027.Models;

namespace MasCMS2027.Services;

/// <summary>
/// Seiten: eine JSON-Datei je Seite unter pages/{id}.json, alle im Speicher gehalten.
/// Jede Inhaltsänderung erhöht <see cref="CmsPage.Revision"/>; weicht die Revision des
/// Editors ab, gibt es einen Konflikt statt eines stillen Überschreibens.
/// Die vorige Fassung landet unter backups/pages/{id}/{revision}.json.
/// </summary>
public class PageService
{
    public const int MaxVersionsKept = 50;

    private readonly CmsPaths _paths;
    private readonly BlockTree _tree;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private Dictionary<string, CmsPage>? _pages;

    public PageService(CmsPaths paths, BlockTree tree)
    {
        _paths = paths;
        _tree = tree;
    }

    private string PagePath(string id) => Path.Combine(_paths.PagesDir, id + ".json");
    private string BackupDir(string id) => Path.Combine(_paths.BackupsDir, "pages", id);

    private async Task<Dictionary<string, CmsPage>> LoadAsync()
    {
        if (_pages != null) return _pages;
        await _lock.WaitAsync();
        try
        {
            if (_pages != null) return _pages;
            var dict = new Dictionary<string, CmsPage>(StringComparer.Ordinal);
            if (Directory.Exists(_paths.PagesDir))
            {
                foreach (var file in Directory.GetFiles(_paths.PagesDir, "p_*.json"))
                {
                    var page = JsonFile.Read<CmsPage>(file);
                    if (page != null && CmsIds.IsValid(page.Id, "p_")) dict[page.Id] = page;
                }
            }
            _pages = dict;
            return dict;
        }
        finally { _lock.Release(); }
    }

    public async Task<List<CmsPage>> GetAllAsync()
        => (await LoadAsync()).Values.OrderBy(p => p.Title, StringComparer.CurrentCultureIgnoreCase).ToList();

    public async Task<CmsPage?> GetAsync(string id)
        => (await LoadAsync()).TryGetValue(id ?? "", out var p) ? p : null;

    public async Task<CmsPage?> GetBySlugAsync(string slug)
        => (await LoadAsync()).Values.FirstOrDefault(p => p.Slug.Equals(slug, StringComparison.OrdinalIgnoreCase));

    public async Task<CmsPage> CreateAsync(string title)
    {
        title = (title ?? "").Trim();
        if (title.Length == 0) throw new CmsValidationException("Die Seite braucht einen Titel.");
        if (title.Length > 160) title = title[..160];

        await LoadAsync();
        await _lock.WaitAsync();
        try
        {
            var page = new CmsPage
            {
                Id = CmsIds.New("p_"),
                Title = title,
                Slug = UniqueSlug(Slug.From(title), null),
                Status = "draft",
                Blocks = _tree.Normalize(new[]
                {
                    new Block { Type = "heading", Settings = new() { ["text"] = title, ["level"] = "1", ["align"] = "left" } }
                })
            };
            await JsonFile.WriteAsync(PagePath(page.Id), page);
            _pages![page.Id] = page;
            return page;
        }
        finally { _lock.Release(); }
    }

    /// <summary>Für den Demo-Inhalt: Seite mit fester Id und fertigem Inhalt anlegen.</summary>
    public async Task ImportAsync(CmsPage page)
    {
        await LoadAsync();
        await _lock.WaitAsync();
        try
        {
            page.Blocks = _tree.Normalize(page.Blocks);
            page.Slug = UniqueSlug(page.Slug, page.Id);
            await JsonFile.WriteAsync(PagePath(page.Id), page);
            _pages![page.Id] = page;
        }
        finally { _lock.Release(); }
    }

    public async Task UpdateSettingsAsync(string id, string title, string slug, string metaDescription,
        string status, string visibilityRole)
    {
        title = (title ?? "").Trim();
        if (title.Length == 0) throw new CmsValidationException("Die Seite braucht einen Titel.");
        slug = (slug ?? "").Trim().ToLowerInvariant();
        if (slug.Length == 0) slug = Slug.From(title);
        if (!Slug.IsValid(slug))
            throw new CmsValidationException("Der Kurzname darf nur Kleinbuchstaben, Ziffern und Bindestriche enthalten.");
        if (Slug.Reserved.Contains(slug))
            throw new CmsValidationException($"Der Kurzname «{slug}» ist vom System belegt.");

        await LoadAsync();
        await _lock.WaitAsync();
        try
        {
            var page = _pages!.GetValueOrDefault(id) ?? throw new CmsValidationException("Seite nicht gefunden.");
            if (_pages!.Values.Any(p => p.Id != id && p.Slug.Equals(slug, StringComparison.OrdinalIgnoreCase)))
                throw new CmsValidationException($"Der Kurzname «{slug}» wird schon von einer anderen Seite verwendet.");

            page.Title = title.Length > 160 ? title[..160] : title;
            page.Slug = slug;
            page.MetaDescription = Limit((metaDescription ?? "").Trim(), 300);
            page.Status = status == "published" ? "published" : "draft";
            page.VisibilityRole = string.IsNullOrWhiteSpace(visibilityRole) ? CmsRoles.Public : visibilityRole.Trim();
            page.UpdatedAt = DateTime.UtcNow;
            await JsonFile.WriteAsync(PagePath(id), page);
        }
        finally { _lock.Release(); }
    }

    /// <summary>Speichert einen bereits normalisierten Blockbaum. Wirft <see cref="CmsConflictException"/> bei abweichender Revision.</summary>
    public async Task<CmsPage> SaveBlocksAsync(string id, int expectedRevision, List<Block> blocks)
    {
        await LoadAsync();
        await _lock.WaitAsync();
        try
        {
            var page = _pages!.GetValueOrDefault(id) ?? throw new CmsValidationException("Seite nicht gefunden.");
            if (page.Revision != expectedRevision)
                throw new CmsConflictException(
                    $"Die Seite wurde zwischenzeitlich gespeichert (Fassung {page.Revision}). Bitte die Seite neu laden; Ihre Änderungen gehen dabei verloren, wenn Sie sie nicht vorher kopieren.");

            await BackupAsync(page);
            page.Blocks = blocks;
            page.Revision++;
            page.UpdatedAt = DateTime.UtcNow;
            await JsonFile.WriteAsync(PagePath(id), page);
            return page;
        }
        finally { _lock.Release(); }
    }

    public Task<List<PageVersion>> GetVersionsAsync(string id)
    {
        var dir = BackupDir(id);
        if (!Directory.Exists(dir)) return Task.FromResult(new List<PageVersion>());
        var versions = Directory.GetFiles(dir, "*.json")
            .Select(f => (file: f, ok: int.TryParse(Path.GetFileNameWithoutExtension(f), out var rev), rev))
            .Where(x => x.ok)
            .Select(x => new PageVersion(x.rev, JsonFile.Read<CmsPage>(x.file)?.UpdatedAt ?? System.IO.File.GetLastWriteTimeUtc(x.file)))
            .OrderByDescending(v => v.Revision)
            .ToList();
        return Task.FromResult(versions);
    }

    /// <summary>Holt den Inhalt einer früheren Fassung zurück. Der aktuelle Stand wird vorher gesichert.</summary>
    public async Task RestoreAsync(string id, int revision)
    {
        var old = JsonFile.Read<CmsPage>(Path.Combine(BackupDir(id), revision + ".json"))
                  ?? throw new CmsValidationException("Diese Fassung gibt es nicht mehr.");
        var current = await GetAsync(id) ?? throw new CmsValidationException("Seite nicht gefunden.");
        await SaveBlocksAsync(id, current.Revision, _tree.Normalize(old.Blocks));
    }

    public async Task<CmsPage> DuplicateAsync(string id)
    {
        var source = await GetAsync(id) ?? throw new CmsValidationException("Seite nicht gefunden.");
        await _lock.WaitAsync();
        try
        {
            // Blöcke über die Normalisierung kopieren: neue Objekte, IDs bleiben (sind nur je Seite eindeutig).
            var copy = new CmsPage
            {
                Id = CmsIds.New("p_"),
                Title = Limit(source.Title + " (Kopie)", 160),
                Slug = UniqueSlug(source.Slug + "-kopie", null),
                MetaDescription = source.MetaDescription,
                Status = "draft",
                VisibilityRole = source.VisibilityRole,
                Blocks = _tree.Normalize(source.Blocks)
            };
            await JsonFile.WriteAsync(PagePath(copy.Id), copy);
            _pages![copy.Id] = copy;
            return copy;
        }
        finally { _lock.Release(); }
    }

    /// <summary>Entfernt die Seite. Die Datei wird nicht gelöscht, sondern unter backups/deleted/ abgelegt.</summary>
    public async Task DeleteAsync(string id)
    {
        await LoadAsync();
        await _lock.WaitAsync();
        try
        {
            if (!_pages!.Remove(id)) return;
            var src = PagePath(id);
            if (System.IO.File.Exists(src))
            {
                var dest = Path.Combine(_paths.BackupsDir, "deleted", $"{id}-{DateTime.UtcNow:yyyyMMddHHmmss}.json");
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                System.IO.File.Move(src, dest, overwrite: true);
            }
        }
        finally { _lock.Release(); }
    }

    private async Task BackupAsync(CmsPage page)
    {
        var dir = BackupDir(page.Id);
        await JsonFile.WriteAsync(Path.Combine(dir, page.Revision + ".json"), page);

        // Nur die letzten Fassungen behalten.
        var old = Directory.GetFiles(dir, "*.json")
            .Select(f => (file: f, ok: int.TryParse(Path.GetFileNameWithoutExtension(f), out var rev), rev))
            .Where(x => x.ok)
            .OrderByDescending(x => x.rev)
            .Skip(MaxVersionsKept);
        foreach (var x in old) System.IO.File.Delete(x.file);
    }

    private string UniqueSlug(string baseSlug, string? ownId)
    {
        var slug = Slug.IsValid(baseSlug) ? baseSlug : Slug.From(baseSlug);
        if (Slug.Reserved.Contains(slug)) slug += "-seite";
        var candidate = slug;
        var n = 2;
        while (_pages!.Values.Any(p => p.Id != ownId && p.Slug.Equals(candidate, StringComparison.OrdinalIgnoreCase)))
            candidate = $"{slug}-{n++}";
        return candidate;
    }

    private static string Limit(string s, int max) => s.Length <= max ? s : s[..max];
}
