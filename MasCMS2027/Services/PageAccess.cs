using System.Security.Claims;
using MasCMS2027.Models;

namespace MasCMS2027.Services;

/// <summary>Wer darf eine Seite sehen? Öffentlich, oder Rolle der Seite, Administratoren immer.</summary>
public static class PageAccess
{
    public static bool CanManage(ClaimsPrincipal user) => user.IsInRole(CmsRoles.Administrator);

    public static bool CanView(CmsPage page, ClaimsPrincipal user)
    {
        var role = string.IsNullOrWhiteSpace(page.VisibilityRole) ? CmsRoles.Public : page.VisibilityRole;
        if (role.Equals(CmsRoles.Public, StringComparison.OrdinalIgnoreCase)) return true;
        if (user.Identity?.IsAuthenticated != true) return false;
        return user.IsInRole(CmsRoles.Administrator) || user.IsInRole(role);
    }

    /// <summary>Öffentlich erreichbar: veröffentlicht und sichtbar für den Benutzer.</summary>
    public static bool IsVisible(CmsPage page, ClaimsPrincipal user) => page.IsPublished && CanView(page, user);
}
