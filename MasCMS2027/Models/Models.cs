using MasCMS.PageBuilder.Model;

namespace MasCMS2027.Models;

// ── Benutzer und Rollen (Modell wie MyCMS2026) ───────────────────────────────

public class AppUser
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string UserName { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public List<string> Roles { get; set; } = new();
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int LoginCount { get; set; }
    public DateTime? LastLoginAt { get; set; }

    // Brute-Force-Schutz: Fehlversuche zählen und Konto temporär sperren.
    public int AccessFailedCount { get; set; }
    public DateTime? LockoutEnd { get; set; }
}

public class Role
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public int SortOrder { get; set; } = 50;
}

public static class CmsRoles
{
    public const string Administrator = "Administrator";
    public const string Member = "Member";

    /// <summary>Kein echter Rollenname: Seite ist für alle sichtbar, auch ohne Anmeldung.</summary>
    public const string Public = "Public";

    public static readonly string[] BuiltIn = { Administrator, Member };
}

// ── Website ──────────────────────────────────────────────────────────────────

public class SiteConfig
{
    public string Name { get; set; } = "MasCMS";
    public string Tagline { get; set; } = "";
    public string Theme { get; set; } = "klar";
    public string HomePageId { get; set; } = "";

    /// <summary>"header": Anmelden-Schaltfläche rechts in der Kopfzeile; "off": ausgeblendet (Block «Anmeldung» setzt sie dann bewusst).</summary>
    public string LoginButton { get; set; } = "header";

    /// <summary>Zusätzliches CSS für die ganze Website, wird über /theme.css ausgeliefert.</summary>
    public string ExtraCss { get; set; } = "";

    /// <summary>
    /// Öffentliche Seiten für Suchmaschinen freigeben (sonst noindex, robots.txt sperrt alles, keine Sitemap).
    /// Neue Websites starten gesperrt; freigeben erst, wenn die Website unter ihrer endgültigen Adresse läuft.
    /// </summary>
    public bool AllowIndexing { get; set; }

    /// <summary>
    /// Hauptadresse, z.B. "https://www.beispiel.ch" (nur Protokoll und Domain). Gesetzt: Aufrufe über einen
    /// anderen Hostnamen werden per 301 dorthin umgeleitet (ausser Verwaltung und localhost), Sitemap und
    /// canonical verwenden sie. Leer: Adresse der Anfrage.
    /// </summary>
    public string PrimaryUrl { get; set; } = "";

    /// <summary>Permanente Weiterleitungen alter Adressen, z.B. nach dem Umzug von einer anderen Website.</summary>
    public List<SiteRedirect> Redirects { get; set; } = new();

    public int MaxUploadMb { get; set; } = 5;

    /// <summary>
    /// Besucherstatistik: Adresse des Tracker-Skripts (https) und Kennung der Website beim Statistikdienst.
    /// Nur wenn beide gesetzt sind, binden öffentliche Seiten das Skript ein (nicht in der Vorschau).
    /// </summary>
    public string TrackerScriptUrl { get; set; } = "";
    public string TrackerSiteId { get; set; } = "";

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Weiterleitung: From ist ein normalisierter Pfad ("/alte-seite"), To ein Pfad der Website oder eine absolute Adresse.</summary>
public class SiteRedirect
{
    public string From { get; set; } = "";
    public string To { get; set; } = "";
}

// ── Seiten ───────────────────────────────────────────────────────────────────

public class CmsPage
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Slug { get; set; } = "";
    public string MetaDescription { get; set; } = "";

    /// <summary>"draft" oder "published".</summary>
    public string Status { get; set; } = "draft";

    /// <summary>"Public" oder ein Rollenname. Administratoren sehen jede Seite.</summary>
    public string VisibilityRole { get; set; } = CmsRoles.Public;

    public List<Block> Blocks { get; set; } = new();
    public int Revision { get; set; } = 1;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public bool IsPublished => Status == "published";
}

public sealed record PageVersion(int Revision, DateTime UpdatedAt);

/// <summary>Kopf- und Fusszeile, gelten für alle Seiten.</summary>
public class LayoutDoc
{
    public int Revision { get; set; } = 1;
    public List<Block> Header { get; set; } = new();
    public List<Block> Footer { get; set; } = new();
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

// ── Menüs ────────────────────────────────────────────────────────────────────

public class MenusDoc
{
    public List<Menu> Menus { get; set; } = new();
}

public class Menu
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public List<MenuItem> Items { get; set; } = new();
}

public class MenuItem
{
    public string Id { get; set; } = "";
    public string Label { get; set; } = "";

    /// <summary>"page" oder "url".</summary>
    public string Kind { get; set; } = "page";

    public string PageId { get; set; } = "";
    public string Url { get; set; } = "";
    public bool NewTab { get; set; }
    public List<MenuItem> Children { get; set; } = new();
}

// ── Medien ───────────────────────────────────────────────────────────────────

public class MediaItem
{
    public string Id { get; set; } = "";

    /// <summary>Dateiname unter uploads/, z.B. m_0123456789ab.png.</summary>
    public string File { get; set; } = "";

    /// <summary>Ursprünglicher Dateiname (bereinigt), für die Anzeige.</summary>
    public string Name { get; set; } = "";

    public string Mime { get; set; } = "";
    public int Width { get; set; }
    public int Height { get; set; }
    public long Size { get; set; }

    /// <summary>"image", "video" (MP4) oder "file" (PDF).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string Kind => Mime.StartsWith("image/", StringComparison.Ordinal) ? "image"
        : Mime.StartsWith("video/", StringComparison.Ordinal) ? "video" : "file";

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsImage => Kind == "image";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
