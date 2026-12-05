using System.Text.RegularExpressions;
using MasCMS.PageBuilder.Core;
using MasCMS2027.Infrastructure;
using MasCMS2027.Models;

namespace MasCMS2027.Services;

/// <summary>
/// Medien: Bilder unter uploads/{id}.{ext}, Liste in media.json.
/// Typ wird am Inhalt erkannt (JPEG, PNG, GIF, WebP), nicht an Endung oder Browserangabe.
/// </summary>
public partial class MediaService
{
    private readonly CmsPaths _paths;
    private readonly string _file;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private List<MediaItem>? _cache;

    public MediaService(CmsPaths paths)
    {
        _paths = paths;
        _file = paths.File("media.json");
    }

    private async Task<List<MediaItem>> LoadAsync()
    {
        if (_cache != null) return _cache;
        await _lock.WaitAsync();
        try
        {
            _cache ??= JsonFile.Read<List<MediaItem>>(_file) ?? new();
            return _cache;
        }
        finally { _lock.Release(); }
    }

    public async Task<List<MediaItem>> GetAllAsync()
        => (await LoadAsync()).OrderByDescending(m => m.CreatedAt).ToList();

    public async Task<MediaItem?> GetAsync(string id)
        => (await LoadAsync()).FirstOrDefault(m => m.Id == id);

    public async Task<MediaItem?> GetByFileAsync(string file)
        => (await LoadAsync()).FirstOrDefault(m => m.File.Equals(file, StringComparison.OrdinalIgnoreCase));

    public string PhysicalPath(MediaItem item) => Path.Combine(_paths.UploadsDir, item.File);

    public async Task<MediaItem> UploadAsync(IFormFile file, int maxMb)
    {
        if (file.Length == 0) throw new CmsValidationException("Die Datei ist leer.");
        if (file.Length > maxMb * 1024L * 1024L)
            throw new CmsValidationException($"«{file.FileName}» ist grösser als {maxMb} MB.");

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms);
        return await StoreAsync(ms.ToArray(), file.FileName);
    }

    public async Task<MediaItem> StoreAsync(byte[] bytes, string originalName)
    {
        var info = ImageInfo.Detect(bytes)
                   ?? throw new CmsValidationException($"«{originalName}» ist kein JPEG-, PNG-, GIF- oder WebP-Bild.");

        var id = CmsIds.New("m_");
        var item = new MediaItem
        {
            Id = id,
            File = $"{id}.{info.Extension}",
            Name = CleanName(originalName),
            Mime = info.Mime,
            Width = info.Width,
            Height = info.Height,
            Size = bytes.LongLength
        };

        Directory.CreateDirectory(_paths.UploadsDir);
        await System.IO.File.WriteAllBytesAsync(PhysicalPath(item), bytes);

        var list = (await LoadAsync()).ToList();
        list.Add(item);
        await SaveAsync(list);
        return item;
    }

    public async Task RenameAsync(string id, string name)
    {
        var list = (await LoadAsync()).ToList();
        var item = list.FirstOrDefault(m => m.Id == id) ?? throw new CmsValidationException("Medium nicht gefunden.");
        item.Name = CleanName(name);
        await SaveAsync(list);
    }

    public async Task DeleteAsync(string id)
    {
        var list = (await LoadAsync()).ToList();
        var item = list.FirstOrDefault(m => m.Id == id);
        if (item == null) return;
        var path = PhysicalPath(item);
        if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
        list.Remove(item);
        await SaveAsync(list);
    }

    private async Task SaveAsync(List<MediaItem> list)
    {
        await _lock.WaitAsync();
        try
        {
            await JsonFile.WriteAsync(_file, list);
            _cache = list;
        }
        finally { _lock.Release(); }
    }

    private static string CleanName(string name)
    {
        var n = UnsafeChars().Replace(Path.GetFileName(name ?? "").Trim(), "");
        if (n.Length > 120) n = n[..120];
        return n.Length == 0 ? "Bild" : n;
    }

    [GeneratedRegex(@"[\x00-\x1F<>""]")]
    private static partial Regex UnsafeChars();

    /// <summary>Erlaubte Dateinamen unter /media/.</summary>
    [GeneratedRegex(@"^m_[a-f0-9]{8,24}\.(png|jpg|gif|webp)$")]
    public static partial Regex FileNamePattern();
}
