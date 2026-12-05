using System.Text.RegularExpressions;
using MasCMS2027.Infrastructure;
using MasCMS2027.Models;

namespace MasCMS2027.Services;

/// <summary>Rollen in roles.json, Aufbau wie RoleService in MyCMS2026.</summary>
public partial class RoleService
{
    private static readonly List<Role> DefaultRoles =
    [
        new() { Name = CmsRoles.Member, Description = "Mitglied – sieht Seiten, die für Mitglieder freigegeben sind.", SortOrder = 10 },
        new() { Name = CmsRoles.Administrator, Description = "Verwaltet Seiten, Menüs, Medien, Themes und Benutzer. Sieht alle Seiten.", SortOrder = 99 },
    ];

    private readonly string _file;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private List<Role>? _cache;

    public RoleService(CmsPaths paths) => _file = paths.File("roles.json");

    private async Task<List<Role>> LoadAsync()
    {
        if (_cache is not null) return _cache;
        var roles = JsonFile.Read<List<Role>>(_file);
        if (roles is null)
        {
            roles = DefaultRoles.Select(r => new Role { Name = r.Name, Description = r.Description, SortOrder = r.SortOrder }).ToList();
            await JsonFile.WriteAsync(_file, roles);
        }
        _cache = roles;
        return roles;
    }

    public async Task<List<Role>> GetAllAsync()
    {
        await _lock.WaitAsync();
        try { return (await LoadAsync()).OrderBy(r => r.SortOrder).ThenBy(r => r.Name).ToList(); }
        finally { _lock.Release(); }
    }

    public async Task<List<string>> GetNamesAsync() => (await GetAllAsync()).Select(r => r.Name).ToList();

    public async Task CreateAsync(string name, string description, int sortOrder)
    {
        name = (name ?? "").Trim();
        if (!NamePattern().IsMatch(name))
            throw new CmsValidationException("Rollennamen: 2 bis 40 Zeichen, Buchstaben, Ziffern, Bindestrich, ohne Leerzeichen.");
        if (name.Equals(CmsRoles.Public, StringComparison.OrdinalIgnoreCase))
            throw new CmsValidationException("«Public» ist reserviert (öffentliche Seiten).");

        await _lock.WaitAsync();
        try
        {
            var roles = await LoadAsync();
            if (roles.Any(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                throw new CmsValidationException($"Die Rolle «{name}» gibt es schon.");
            var list = roles.ToList();
            list.Add(new Role { Name = name, Description = (description ?? "").Trim(), SortOrder = sortOrder });
            await JsonFile.WriteAsync(_file, list);
            _cache = list;
        }
        finally { _lock.Release(); }
    }

    public async Task DeleteAsync(string name)
    {
        if (CmsRoles.BuiltIn.Contains(name, StringComparer.OrdinalIgnoreCase))
            throw new CmsValidationException("Die Standardrollen können nicht gelöscht werden.");
        await _lock.WaitAsync();
        try
        {
            var list = (await LoadAsync()).Where(r => !r.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();
            await JsonFile.WriteAsync(_file, list);
            _cache = list;
        }
        finally { _lock.Release(); }
    }

    [GeneratedRegex("^[A-Za-zÄÖÜäöü0-9][A-Za-zÄÖÜäöü0-9-]{1,39}$")]
    private static partial Regex NamePattern();
}
