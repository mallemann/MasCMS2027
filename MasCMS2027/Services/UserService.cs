using System.Security.Claims;
using MasCMS2027.Infrastructure;
using MasCMS2027.Models;

namespace MasCMS2027.Services;

/// <summary>Ergebnis einer Anmeldeprüfung inkl. Brute-Force-Sperre.</summary>
public enum LoginStatus { Success, InvalidCredentials, LockedOut }

public record LoginResult(LoginStatus Status, AppUser? User, DateTime? LockoutEnd = null);

/// <summary>
/// Benutzer in users.json, BCrypt-Hashes, Sperre nach Fehlversuchen.
/// Aufbau wie UserService in MyCMS2026 (ohne Kontexte und ohne Passwort-Reset per Mail).
/// </summary>
public class UserService
{
    public const string AuthScheme = "MasCMSCookies";
    public const int MinPasswordLength = 10;

    // Brute-Force-Schutz wie MasSafe/MyCMS2026: 5 Fehlversuche -> 15 Minuten Sperre.
    private const int MaxFailedAccessAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    // Für unbekannte Benutzernamen: gleich teure Prüfung, damit die Antwortzeit nichts verrät.
    private static readonly string DummyHash = BCrypt.Net.BCrypt.HashPassword("mascms-dummy-password");

    private readonly string _file;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private List<AppUser>? _cache;

    public UserService(CmsPaths paths) => _file = paths.File("users.json");

    private async Task<List<AppUser>> LoadAsync()
    {
        if (_cache != null) return _cache;
        await _lock.WaitAsync();
        try
        {
            _cache ??= JsonFile.Read<List<AppUser>>(_file) ?? new();
            return _cache;
        }
        finally { _lock.Release(); }
    }

    private async Task SaveAsync(List<AppUser> users)
    {
        await _lock.WaitAsync();
        try
        {
            await JsonFile.WriteAsync(_file, users);
            _cache = users;
        }
        finally { _lock.Release(); }
    }

    public async Task<bool> AnyAsync() => (await LoadAsync()).Count > 0;

    public async Task<LoginResult> ValidateAsync(string userName, string password)
    {
        var users = await LoadAsync();
        var user = users.FirstOrDefault(u =>
            u.UserName.Equals((userName ?? "").Trim(), StringComparison.OrdinalIgnoreCase) && u.IsActive);
        if (user == null)
        {
            BCrypt.Net.BCrypt.Verify(password ?? "", DummyHash);
            return new LoginResult(LoginStatus.InvalidCredentials, null);
        }

        if (user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTime.UtcNow)
            return new LoginResult(LoginStatus.LockedOut, null, user.LockoutEnd);

        if (!BCrypt.Net.BCrypt.Verify(password ?? "", user.PasswordHash))
        {
            user.AccessFailedCount++;
            if (user.AccessFailedCount >= MaxFailedAccessAttempts)
            {
                user.LockoutEnd = DateTime.UtcNow.Add(LockoutDuration);
                user.AccessFailedCount = 0;
                await SaveAsync(users);
                return new LoginResult(LoginStatus.LockedOut, null, user.LockoutEnd);
            }
            await SaveAsync(users);
            return new LoginResult(LoginStatus.InvalidCredentials, null);
        }

        user.AccessFailedCount = 0;
        user.LockoutEnd = null;
        user.LoginCount++;
        user.LastLoginAt = DateTime.UtcNow;
        await SaveAsync(users);
        return new LoginResult(LoginStatus.Success, user);
    }

    public async Task<List<AppUser>> GetAllAsync()
        => (await LoadAsync()).OrderBy(u => u.UserName, StringComparer.CurrentCultureIgnoreCase).ToList();

    public async Task<AppUser?> GetByNameAsync(string userName)
        => (await LoadAsync()).FirstOrDefault(u => u.UserName.Equals(userName, StringComparison.OrdinalIgnoreCase));

    public async Task CreateAsync(string userName, string email, string password, List<string> roles)
    {
        userName = (userName ?? "").Trim();
        if (userName.Length is < 2 or > 60)
            throw new CmsValidationException("Der Benutzername braucht 2 bis 60 Zeichen.");
        if ((password ?? "").Length < MinPasswordLength)
            throw new CmsValidationException($"Das Passwort braucht mindestens {MinPasswordLength} Zeichen.");

        var users = await LoadAsync();
        if (users.Any(u => u.UserName.Equals(userName, StringComparison.OrdinalIgnoreCase)))
            throw new CmsValidationException($"Benutzername '{userName}' ist bereits vergeben.");

        var list = users.ToList();
        list.Add(new AppUser
        {
            UserName = userName,
            Email = (email ?? "").Trim(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            Roles = roles.Distinct().ToList(),
            IsActive = true
        });
        await SaveAsync(list);
    }

    public async Task UpdateAsync(string originalUserName, string email, string? newPassword,
        List<string> roles, bool isActive)
    {
        var users = await LoadAsync();
        var user = users.FirstOrDefault(u => u.UserName.Equals(originalUserName, StringComparison.OrdinalIgnoreCase))
                   ?? throw new CmsValidationException($"Benutzer '{originalUserName}' nicht gefunden.");

        var removesLastAdmin = user.Roles.Contains(CmsRoles.Administrator) &&
                               (!roles.Contains(CmsRoles.Administrator) || !isActive) &&
                               users.Count(u => u.IsActive && u.Roles.Contains(CmsRoles.Administrator)) <= 1;
        if (removesLastAdmin)
            throw new CmsValidationException("Mindestens ein aktiver Administrator muss bleiben.");

        user.Email = (email ?? "").Trim();
        user.Roles = roles.Distinct().ToList();
        user.IsActive = isActive;
        if (!string.IsNullOrWhiteSpace(newPassword))
        {
            if (newPassword.Length < MinPasswordLength)
                throw new CmsValidationException($"Das Passwort braucht mindestens {MinPasswordLength} Zeichen.");
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
            user.LockoutEnd = null;
            user.AccessFailedCount = 0;
        }
        await SaveAsync(users);
    }

    public async Task DeleteAsync(string userName)
    {
        var users = await LoadAsync();
        var user = users.FirstOrDefault(u => u.UserName.Equals(userName, StringComparison.OrdinalIgnoreCase));
        if (user == null) return;
        if (user.Roles.Contains(CmsRoles.Administrator) &&
            users.Count(u => u.IsActive && u.Roles.Contains(CmsRoles.Administrator)) <= 1)
            throw new CmsValidationException("Der letzte Administrator kann nicht gelöscht werden.");
        await SaveAsync(users.Where(u => u != user).ToList());
    }

    public async Task<bool> ChangePasswordAsync(string userName, string currentPassword, string newPassword)
    {
        if ((newPassword ?? "").Length < MinPasswordLength)
            throw new CmsValidationException($"Das neue Passwort braucht mindestens {MinPasswordLength} Zeichen.");
        var users = await LoadAsync();
        var user = users.FirstOrDefault(u => u.UserName.Equals(userName, StringComparison.OrdinalIgnoreCase));
        if (user == null || !BCrypt.Net.BCrypt.Verify(currentPassword ?? "", user.PasswordHash)) return false;
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
        await SaveAsync(users);
        return true;
    }

    /// <summary>Entfernt eine Rolle bei allen Benutzern (beim Löschen der Rolle).</summary>
    public async Task RemoveRoleAsync(string role)
    {
        var users = await LoadAsync();
        foreach (var u in users) u.Roles.RemoveAll(r => r.Equals(role, StringComparison.OrdinalIgnoreCase));
        await SaveAsync(users);
    }

    public ClaimsPrincipal BuildPrincipal(AppUser user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.UserName),
            new(ClaimTypes.Email, user.Email)
        };
        claims.AddRange(user.Roles.Select(r => new Claim(ClaimTypes.Role, r)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, AuthScheme));
    }
}
