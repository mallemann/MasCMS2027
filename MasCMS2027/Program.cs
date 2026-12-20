using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using MasCMS.PageBuilder;
using MasCMS.PageBuilder.Core;
using MasCMS.PageBuilder.Model;
using MasCMS2027.Infrastructure;
using MasCMS2027.Models;
using MasCMS2027.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.RateLimiting;

// UI auf Deutsch, Datums- und Zahlenformat de-CH (MasServer-Konvention).
var culture = new CultureInfo("de-CH");
CultureInfo.DefaultThreadCurrentCulture = culture;
CultureInfo.DefaultThreadCurrentUICulture = culture;

var builder = WebApplication.CreateBuilder(args);

var paths = CmsPaths.FromConfiguration(builder.Configuration, builder.Environment);
builder.Services.AddSingleton(paths);

// DataProtection: Keys in Datei, damit Anmelde-Cookies App-Pool-Neustarts und Deploys überleben.
// Der Ordner liegt im Datenordner und wird nie publiziert (siehe .csproj).
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(paths.KeysDir))
    .SetApplicationName("MasCMS2027");

// Rate-Limiting: schützt Login und Setup vor Brute Force (10 Anfragen/Minute je IP).
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", ctx =>
        RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

builder.Services.AddRazorPages(options =>
{
    // Die ganze Verwaltung nur für Administratoren.
    options.Conventions.AuthorizeFolder("/Admin", "CmsAdmin");
});

builder.Services.AddAuthentication(UserService.AuthScheme)
    .AddCookie(UserService.AuthScheme, options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        options.SlidingExpiration = true;
        options.Cookie.Name = ".MasCMS.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    });

builder.Services.AddAuthorization(options =>
    options.AddPolicy("CmsAdmin", p => p.RequireRole(CmsRoles.Administrator)));

builder.Services.AddAntiforgery(o =>
{
    o.HeaderName = "RequestVerificationToken";
    o.Cookie.Name = ".MasCMS.Antiforgery";
});
builder.Services.AddMemoryCache();

// Pagebuilder (RCL) und Anwendungsdienste
builder.Services.AddMasPageBuilder();
builder.Services.AddSingleton<UserService>();
builder.Services.AddSingleton<RoleService>();
builder.Services.AddSingleton<SiteService>();
builder.Services.AddSingleton<SiteIconService>();
builder.Services.AddSingleton<PageService>();
builder.Services.AddSingleton<LayoutService>();
builder.Services.AddSingleton<MenuService>();
builder.Services.AddSingleton<MediaService>();
builder.Services.AddSingleton<ThemeService>();
builder.Services.AddSingleton<PreviewStore>();
builder.Services.AddScoped<PublicPageBuilder>();
builder.Services.AddScoped<DemoContent>();
builder.Services.AddScoped<EditorSupport>();

var app = builder.Build();

var pathBase = app.Configuration["PathBase"] ?? "";
if (!string.IsNullOrWhiteSpace(pathBase))
    app.UsePathBase(pathBase);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Status/500");
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/Status/{0}");
app.UseHttpsRedirection();

// Sicherheits-Header (MasServer-Konvention)
app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "SAMEORIGIN";
    h["Referrer-Policy"] = "strict-origin-when-cross-origin";
    var p = ctx.Request.Path;
    if (p.StartsWithSegments("/Admin") || p.StartsWithSegments("/Account") || p.StartsWithSegments("/Setup"))
        h["X-Robots-Tag"] = "noindex, nofollow";
    await next();
});

// Ersteinrichtung: solange setup-complete fehlt, führt jede Seite zu /Setup.
app.Use(async (ctx, next) =>
{
    var p = ctx.Request.Path;
    if (!File.Exists(paths.SetupFlag) &&
        !p.StartsWithSegments("/Setup") &&
        !p.StartsWithSegments("/Status") &&
        !p.StartsWithSegments("/css") &&
        !p.StartsWithSegments("/js") &&
        !p.StartsWithSegments("/_content") &&
        !p.Equals("/favicon.svg"))
    {
        ctx.Response.Redirect(ctx.Request.PathBase + "/Setup");
        return;
    }
    await next();
});

// Hauptadresse und Weiterleitungen (301): Liste alter Adressen, "/" am Ende, fremder Hostname.
// Nur GET/HEAD; die Verwaltung bleibt unter jeder Adresse erreichbar (siehe SiteUrls).
var siteForRedirects = app.Services.GetRequiredService<SiteService>();
app.Use(async (ctx, next) =>
{
    if (HttpMethods.IsGet(ctx.Request.Method) || HttpMethods.IsHead(ctx.Request.Method))
    {
        var site = await siteForRedirects.GetAsync();
        var target = SiteUrls.ResolveRedirect(site, ctx.Request.Scheme, ctx.Request.Host.Value ?? "",
            ctx.Request.PathBase.Value ?? "", ctx.Request.Path.Value ?? "", ctx.Request.QueryString.Value ?? "");
        if (target != null)
        {
            ctx.Response.Redirect(target, permanent: true);
            return;
        }
    }
    await next();
});

// /robots.txt aus den Einstellungen – vor UseStaticFiles, damit eine alte wwwroot\robots.txt
// (auf dem Server bleibt sie beim Kopieren liegen) nicht gewinnt.
// Unter einem Unterpfad (masdrive.ch/tb) lesen Suchmaschinen nur die robots.txt im Stamm der Domain;
// wirksam wird diese erst mit eigener Domain. Massgebend bleibt das robots-Meta jeder Seite.
app.Use(async (ctx, next) =>
{
    if (ctx.Request.Path.Equals("/robots.txt", StringComparison.OrdinalIgnoreCase) &&
        (HttpMethods.IsGet(ctx.Request.Method) || HttpMethods.IsHead(ctx.Request.Method)))
    {
        var site = await siteForRedirects.GetAsync();
        var pb = ctx.Request.PathBase.Value ?? "";
        var baseUrl = SiteUrls.BaseUrl(site, ctx.Request.Scheme, ctx.Request.Host.Value ?? "", pb);
        ctx.Response.ContentType = "text/plain; charset=utf-8";
        ctx.Response.Headers.CacheControl = "public, max-age=3600";
        await ctx.Response.WriteAsync(SiteUrls.Robots(baseUrl, pb, site.AllowIndexing));
        return;
    }
    await next();
});

app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// Eigene Endpunkte antworten auch auf HEAD (Suchmaschinen und Prüfwerkzeuge fragen damit vorab; MapGet allein gäbe 404).
// Kestrel lässt bei HEAD den Inhalt weg.
string[] GetHead = ["GET", "HEAD"];

// ── /theme.css: Variablen des aktiven Themes + Eigenheiten + eigenes CSS ─────
app.MapMethods("/theme.css", GetHead, async (HttpContext ctx, SiteService siteSvc, ThemeService themes) =>
{
    var site = await siteSvc.GetAsync();
    var css = themes.Stylesheet(site.Theme, site.ExtraCss);
    var etag = "\"" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(css)))[..16] + "\"";
    ctx.Response.Headers.CacheControl = "no-cache";
    ctx.Response.Headers.ETag = etag;
    if (ctx.Request.Headers.IfNoneMatch == etag) return Results.StatusCode(StatusCodes.Status304NotModified);
    return Results.Text(css, "text/css; charset=utf-8");
});

// ── Website-Icon (Einstellungen): Tab-Symbol und Home-Bildschirm ─────────────
// /apple-touch-icon.png fragt Safari auch ohne Verweis im Stamm der Domain ab.
// Ohne Icon 404 (die Seiten verweisen dann auf favicon.svg).
foreach (var iconPath in new[] { "/site-icon.png", "/apple-touch-icon.png" })
{
    app.MapMethods(iconPath, GetHead, (HttpContext ctx, SiteIconService icon) =>
    {
        if (!icon.Exists) return Results.NotFound();
        ctx.Response.Headers.CacheControl = "public, max-age=86400";
        return Results.File(icon.FilePath, "image/png", lastModified: File.GetLastWriteTimeUtc(icon.FilePath), enableRangeProcessing: false);
    });
}

app.MapMethods("/site.webmanifest", GetHead, async (HttpContext ctx, SiteService siteSvc, SiteIconService icon) =>
{
    if (!icon.Exists) return Results.NotFound();
    var site = await siteSvc.GetAsync();
    ctx.Response.Headers.CacheControl = "no-cache";
    return Results.Text(SiteIconService.Manifest(site.Name, icon.Size, icon.Version), "application/manifest+json; charset=utf-8");
});

// ── /sitemap.xml (robots.txt siehe oben, vor den statischen Dateien) ─────────
app.MapMethods("/sitemap.xml", GetHead, async (HttpContext ctx, SiteService siteSvc, PageService pages) =>
{
    var site = await siteSvc.GetAsync();
    if (!site.AllowIndexing) return Results.NotFound();
    var baseUrl = SiteUrls.BaseUrl(site, ctx.Request.Scheme, ctx.Request.Host.Value ?? "", ctx.Request.PathBase.Value ?? "");
    ctx.Response.Headers.CacheControl = "public, max-age=3600";
    return Results.Text(SiteUrls.Sitemap(baseUrl, site, await pages.GetAllAsync()), "application/xml; charset=utf-8");
});

// ── /Admin/editor-canvas.css: site.css + Theme, beschränkt auf die Arbeitsfläche des Editors ──
// So erscheinen die Blöcke im Editor im Look der Website, ohne die Verwaltung (Bootstrap) zu verändern.
app.MapGet("/Admin/editor-canvas.css", async (HttpContext ctx, SiteService siteSvc, ThemeService themes, IWebHostEnvironment env) =>
{
    var site = await siteSvc.GetAsync();
    var siteCss = "";
    var file = env.WebRootFileProvider.GetFileInfo("css/site.css");
    if (file.Exists)
    {
        using var reader = new StreamReader(file.CreateReadStream());
        siteCss = await reader.ReadToEndAsync();
    }
    var css = MasCMS.PageBuilder.Editor.CssScoper.Scope(siteCss + "\n" + themes.Stylesheet(site.Theme, site.ExtraCss), ".mpb-canvas");
    var etag = "\"" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(css)))[..16] + "\"";
    ctx.Response.Headers.CacheControl = "no-cache";
    ctx.Response.Headers.ETag = etag;
    if (ctx.Request.Headers.IfNoneMatch == etag) return Results.StatusCode(StatusCodes.Status304NotModified);
    return Results.Text(css, "text/css; charset=utf-8");
}).RequireAuthorization("CmsAdmin");

// ── /media/{file}: Bilder, PDF und Videos aus dem Datenordner ───────────────
// Öffentlich, wenn das Medium auf einer öffentlichen Seite, in Kopf-/Fusszeile oder in einem Menü vorkommt
// (als Blockfeld oder als Link auf /media/{datei}). Sonst nur für Benutzer, die mindestens eine Seite
// damit sehen dürfen (oder Administratoren).
app.MapMethods("/media/{file}", GetHead, async (string file, HttpContext ctx, MediaService media, PageService pages,
    LayoutService layout, MenuService menus, BlockRegistry registry) =>
{
    if (!MediaService.FileNamePattern().IsMatch(file)) return Results.NotFound();
    var item = await media.GetByFileAsync(file);
    if (item == null) return Results.NotFound();
    var path = media.PhysicalPath(item);
    if (!File.Exists(path)) return Results.NotFound();

    bool Uses(IEnumerable<Block> blocks) => MediaUsage.Uses(blocks, item, registry);

    var user = ctx.User;
    var doc = await layout.GetAsync();
    var allPages = await pages.GetAllAsync();
    var isPublic = Uses(doc.Header) || Uses(doc.Footer) ||
                   allPages.Any(p => p.IsPublished && p.VisibilityRole == CmsRoles.Public && Uses(p.Blocks)) ||
                   MediaUsage.LinkedFromMenus(await menus.GetAllAsync(), item);
    if (!isPublic)
    {
        var allowed = PageAccess.CanManage(user) || allPages.Any(p => PageAccess.IsVisible(p, user) && Uses(p.Blocks));
        if (!allowed) return Results.NotFound();
        ctx.Response.Headers.CacheControl = "private, max-age=300";
    }
    else
    {
        ctx.Response.Headers.CacheControl = "public, max-age=604800";
    }
    // Videos brauchen Range-Anfragen (Spulen, Safari/iOS spielt sonst nicht ab).
    return Results.File(path, item.Mime, enableRangeProcessing: item.Kind == "video");
});

app.MapRazorPages();

app.Run();
