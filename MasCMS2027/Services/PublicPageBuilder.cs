using MasCMS.PageBuilder.Core;
using MasCMS.PageBuilder.Model;
using MasCMS.PageBuilder.Rendering;
using MasCMS2027.Models;

namespace MasCMS2027.Services;

/// <summary>Alles, was die öffentliche Seitenvorlage (_PublicPage.cshtml) braucht.</summary>
public sealed class PublicPageModel
{
    public required SiteConfig Site { get; init; }
    public required string Title { get; init; }
    public string MetaDescription { get; init; } = "";
    public required IReadOnlyList<Block> Header { get; init; }
    public required IReadOnlyList<Block> Footer { get; init; }
    public required IReadOnlyList<Block> Blocks { get; init; }
    public required CmsRenderContext Context { get; init; }
    public bool IsPreview { get; init; }
    public string PreviewNote { get; init; } = "";
    public string HomeUrl { get; init; } = "/";
    public string ThemeVersion { get; init; } = "";

    /// <summary>Absolute Adresse für &lt;link rel="canonical"&gt;; leer bei Vorschau, Meldungen und geschützten Seiten.</summary>
    public string CanonicalUrl { get; init; } = "";

    /// <summary>Seite, Kopf- oder Fusszeile enthält Galerie oder Slider: blocks.js laden.</summary>
    public bool NeedsScript { get; init; }

    /// <summary>Hinweistext statt Inhalt (leere Website, 404 …).</summary>
    public string? Message { get; init; }
}

/// <summary>Baut Render-Kontext und Seitenmodell für öffentliche Seiten und Vorschauen.</summary>
public sealed class PublicPageBuilder
{
    private readonly PageService _pages;
    private readonly MediaService _media;
    private readonly MenuService _menus;
    private readonly SiteService _site;
    private readonly LayoutService _layout;
    private readonly BlockRegistry _registry;

    public PublicPageBuilder(PageService pages, MediaService media, MenuService menus, SiteService site, LayoutService layout,
        BlockRegistry registry)
    {
        _registry = registry;
        _pages = pages;
        _media = media;
        _menus = menus;
        _site = site;
        _layout = layout;
    }

    public async Task<CmsRenderContext> CreateContextAsync(HttpContext http, string currentPageId, bool isPreview)
    {
        var site = await _site.GetAsync();
        var pathBase = http.Request.PathBase.Value ?? "";
        var user = http.User;
        var account = new AccountState(
            IsAuthenticated: user.Identity?.IsAuthenticated == true,
            CanManage: PageAccess.CanManage(user),
            UserName: user.Identity?.Name ?? "",
            LoginUrl: pathBase + "/Account/Login?returnUrl=" + Uri.EscapeDataString(pathBase + http.Request.Path + http.Request.QueryString),
            AdminUrl: pathBase + "/Admin",
            LogoutUrl: pathBase + "/Account/Logout",
            IsPreview: isPreview);

        return new CmsRenderContext(
            await _pages.GetAllAsync(), await _media.GetAllAsync(), await _menus.GetAllAsync(),
            site, user, pathBase, currentPageId, isPreview, account);
    }

    public async Task<PublicPageModel> BuildAsync(HttpContext http, CmsPage? page, IReadOnlyList<Block>? blocksOverride = null,
        LayoutDoc? layoutOverride = null, bool isPreview = false, string previewNote = "", string? message = null, string? title = null)
    {
        var site = await _site.GetAsync();
        var layout = layoutOverride ?? await _layout.GetAsync();
        var ctx = await CreateContextAsync(http, page?.Id ?? "", isPreview);
        var pathBase = http.Request.PathBase.Value ?? "";
        var blocks = blocksOverride ?? page?.Blocks ?? new List<Block>();
        return new PublicPageModel
        {
            Site = site,
            Title = title ?? page?.Title ?? site.Name,
            MetaDescription = page?.MetaDescription ?? site.Tagline,
            Header = layout.Header,
            Footer = layout.Footer,
            Blocks = blocks,
            NeedsScript = message is null && (BlockWalker.NeedsScript(blocks, _registry) ||
                          BlockWalker.NeedsScript(layout.Header, _registry) || BlockWalker.NeedsScript(layout.Footer, _registry)),
            Context = ctx,
            IsPreview = isPreview,
            PreviewNote = previewNote,
            HomeUrl = pathBase.Length == 0 ? "/" : pathBase + "/",
            ThemeVersion = site.UpdatedAt.Ticks.ToString("x"),
            CanonicalUrl = page != null && !isPreview && message is null && SiteUrls.IndexablePages([page]).Any()
                ? SiteUrls.PageUrl(SiteUrls.BaseUrl(site, http.Request.Scheme, http.Request.Host.Value ?? "", pathBase), site, page)
                : "",
            Message = message
        };
    }
}
