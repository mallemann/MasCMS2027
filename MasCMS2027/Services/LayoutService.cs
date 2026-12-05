using MasCMS.PageBuilder.Model;
using MasCMS2027.Infrastructure;
using MasCMS2027.Models;

namespace MasCMS2027.Services;

/// <summary>Kopf- und Fusszeile in layout.json, mit Revision und Backups wie bei Seiten.</summary>
public class LayoutService
{
    private readonly CmsPaths _paths;
    private readonly string _file;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private LayoutDoc? _cache;

    public LayoutService(CmsPaths paths)
    {
        _paths = paths;
        _file = paths.File("layout.json");
    }

    public async Task<LayoutDoc> GetAsync()
    {
        if (_cache != null) return _cache;
        await _lock.WaitAsync();
        try
        {
            _cache ??= JsonFile.Read<LayoutDoc>(_file) ?? new LayoutDoc();
            return _cache;
        }
        finally { _lock.Release(); }
    }

    /// <summary>Speichert einen Bereich ("header" oder "footer"). Blöcke müssen normalisiert sein.</summary>
    public async Task<LayoutDoc> SaveAreaAsync(string area, int expectedRevision, List<Block> blocks)
    {
        var doc = await GetAsync();
        await _lock.WaitAsync();
        try
        {
            if (doc.Revision != expectedRevision)
                throw new CmsConflictException($"Kopf- oder Fusszeile wurde zwischenzeitlich gespeichert (Fassung {doc.Revision}). Bitte neu laden.");

            await JsonFile.WriteAsync(Path.Combine(_paths.BackupsDir, "layout", doc.Revision + ".json"), doc);
            var next = new LayoutDoc
            {
                Revision = doc.Revision + 1,
                Header = area == "header" ? blocks : doc.Header,
                Footer = area == "footer" ? blocks : doc.Footer,
                UpdatedAt = DateTime.UtcNow
            };
            await JsonFile.WriteAsync(_file, next);
            _cache = next;
            return next;
        }
        finally { _lock.Release(); }
    }

    /// <summary>Für Demo-Inhalt und Ersteinrichtung.</summary>
    public async Task ReplaceAsync(List<Block> header, List<Block> footer)
    {
        await _lock.WaitAsync();
        try
        {
            var doc = new LayoutDoc { Revision = (_cache?.Revision ?? 0) + 1, Header = header, Footer = footer };
            await JsonFile.WriteAsync(_file, doc);
            _cache = doc;
        }
        finally { _lock.Release(); }
    }
}
