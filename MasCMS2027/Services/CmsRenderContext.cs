using System.Security.Claims;
using MasCMS.PageBuilder.Core;
using MasCMS.PageBuilder.Rendering;
using MasCMS2027.Models;

namespace MasCMS2027.Services;

/// <summary>
/// Die MasCMS2027-Implementierung von <see cref="IBlockRenderContext"/>:
/// löst Medien, Menüs (inkl. Sichtbarkeit je Rolle) und Adressen mit PathBase auf.
/// </summary>
public sealed class CmsRenderContext : IBlockRenderContext
{
    private readonly Dictionary<string, MediaItem> _media;
    private readonly Dictionary<string, Menu> _menus;
    private readonly Dictionary<string, CmsPage> _pages;
    private readonly string _homePageId;
    private readonly string _pathBase;
    private readonly ClaimsPrincipal _user;
    private readonly Dictionary<string, MenuRef?> _menuCache = new();

    public CmsRenderContext(
        IEnumerable<CmsPage> pages, IEnumerable<MediaItem> media, IEnumerable<Menu> menus,
        SiteConfig site, ClaimsPrincipal user, string pathBase, string currentPageId, bool isPreview, AccountState account)
    {
        _pages = pages.ToDictionary(p => p.Id);
        _media = media.ToDictionary(m => m.Id);
        _menus = menus.ToDictionary(m => m.Id);
        _homePageId = site.HomePageId;
        _pathBase = pathBase.TrimEnd('/');
        _user = user;
        CurrentPageId = currentPageId;
        IsPreview = isPreview;
        Account = account;
    }

    public string CurrentPageId { get; }
    public bool IsPreview { get; }
    public AccountState Account { get; }

    public MediaRef? GetMedia(string mediaId)
        => _media.TryGetValue(mediaId ?? "", out var m)
            ? new MediaRef(_pathBase + "/media/" + m.File, m.Width, m.Height, m.Name, m.Mime)
            : null;

    public MenuRef? GetMenu(string menuId)
    {
        if (string.IsNullOrEmpty(menuId)) return null;
        if (_menuCache.TryGetValue(menuId, out var cached)) return cached;
        MenuRef? result = null;
        if (_menus.TryGetValue(menuId, out var menu))
            result = new MenuRef(menu.Name, Links(menu.Items));
        _menuCache[menuId] = result;
        return result;
    }

    public string ResolveUrl(string href)
        => href.StartsWith('/') && !href.StartsWith("//") ? (_pathBase + href) : href;

    /// <summary>Öffentliche Adresse einer Seite, oder "" wenn sie nicht veröffentlicht/sichtbar ist.</summary>
    public string PageUrl(string pageId)
    {
        if (!_pages.TryGetValue(pageId ?? "", out var page) || !PageAccess.IsVisible(page, _user)) return "";
        return page.Id == _homePageId ? (_pathBase.Length == 0 ? "/" : _pathBase + "/") : _pathBase + "/" + page.Slug;
    }

    private List<MenuLink> Links(IEnumerable<MenuItem> items)
    {
        var result = new List<MenuLink>();
        foreach (var item in items)
        {
            string href;
            var current = false;
            if (item.Kind == "url")
            {
                href = SafeUrl.Clean(item.Url);
                href = href.Length == 0 ? "#" : ResolveUrl(href);
            }
            else
            {
                href = PageUrl(item.PageId);
                if (href.Length == 0) continue;   // Entwurf, gelöscht oder für diese Rolle nicht sichtbar
                current = item.PageId == CurrentPageId;
            }
            result.Add(new MenuLink(item.Label, href, current, item.NewTab, Links(item.Children)));
        }
        return result;
    }
}
