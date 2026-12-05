using System.Text.Json;
using MasCMS.PageBuilder.Core;
using MasCMS2027.Infrastructure;
using MasCMS2027.Models;

namespace MasCMS2027.Services;

/// <summary>Menüs in menus.json. Höchstens drei Ebenen, höchstens 200 Einträge je Menü.</summary>
public class MenuService
{
    public const int MaxDepth = 3;
    public const int MaxItems = 200;

    private readonly string _file;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private MenusDoc? _cache;

    public MenuService(CmsPaths paths) => _file = paths.File("menus.json");

    private async Task<MenusDoc> LoadAsync()
    {
        if (_cache != null) return _cache;
        await _lock.WaitAsync();
        try
        {
            _cache ??= JsonFile.Read<MenusDoc>(_file) ?? new MenusDoc();
            return _cache;
        }
        finally { _lock.Release(); }
    }

    private async Task SaveAsync(MenusDoc doc)
    {
        await _lock.WaitAsync();
        try
        {
            await JsonFile.WriteAsync(_file, doc);
            _cache = doc;
        }
        finally { _lock.Release(); }
    }

    public async Task<List<Menu>> GetAllAsync()
        => (await LoadAsync()).Menus.OrderBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

    public async Task<Menu?> GetAsync(string id)
        => (await LoadAsync()).Menus.FirstOrDefault(m => m.Id == id);

    public async Task<Menu> CreateAsync(string name)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0) throw new CmsValidationException("Das Menü braucht einen Namen.");
        var doc = await LoadAsync();
        var menu = new Menu { Id = CmsIds.New("n_"), Name = Limit(name, 80) };
        await SaveAsync(new MenusDoc { Menus = doc.Menus.Append(menu).ToList() });
        return menu;
    }

    /// <summary>Speichert Name und Einträge. <paramref name="itemsJson"/> kommt vom Menü-Editor (menus.js).</summary>
    public async Task SaveAsync(string id, string name, string itemsJson, ISet<string> validPageIds)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0) throw new CmsValidationException("Das Menü braucht einen Namen.");

        List<MenuItem>? raw;
        try { raw = JsonSerializer.Deserialize<List<MenuItem>>(itemsJson ?? "[]", JsonFile.Options); }
        catch (JsonException) { throw new CmsValidationException("Die Menüeinträge sind ungültig."); }

        var count = 0;
        var items = Normalize(raw ?? new(), 1, ref count, validPageIds);

        var doc = await LoadAsync();
        var menu = doc.Menus.FirstOrDefault(m => m.Id == id) ?? throw new CmsValidationException("Menü nicht gefunden.");
        var updated = new Menu { Id = menu.Id, Name = Limit(name, 80), Items = items };
        await SaveAsync(new MenusDoc { Menus = doc.Menus.Select(m => m.Id == id ? updated : m).ToList() });
    }

    public async Task ReplaceAllAsync(List<Menu> menus) => await SaveAsync(new MenusDoc { Menus = menus });

    public async Task DeleteAsync(string id)
    {
        var doc = await LoadAsync();
        await SaveAsync(new MenusDoc { Menus = doc.Menus.Where(m => m.Id != id).ToList() });
    }

    private static List<MenuItem> Normalize(List<MenuItem> input, int depth, ref int count, ISet<string> validPageIds)
    {
        var result = new List<MenuItem>();
        foreach (var item in input)
        {
            if (++count > MaxItems) throw new CmsValidationException($"Zu viele Einträge (höchstens {MaxItems}).");
            var kind = item.Kind == "url" ? "url" : "page";
            var clean = new MenuItem
            {
                Id = CmsIds.IsValid(item.Id, "i_") ? item.Id : CmsIds.New("i_"),
                Label = Limit((item.Label ?? "").Trim(), 80),
                Kind = kind,
                PageId = kind == "page" && validPageIds.Contains(item.PageId ?? "") ? item.PageId! : "",
                Url = kind == "url" ? SafeUrl.Clean(item.Url) : "",
                NewTab = item.NewTab
            };
            if (clean.Label.Length == 0) clean.Label = "Eintrag";
            if (depth < MaxDepth && item.Children is { Count: > 0 })
                clean.Children = Normalize(item.Children, depth + 1, ref count, validPageIds);
            result.Add(clean);
        }
        return result;
    }

    private static string Limit(string s, int max) => s.Length <= max ? s : s[..max];
}
