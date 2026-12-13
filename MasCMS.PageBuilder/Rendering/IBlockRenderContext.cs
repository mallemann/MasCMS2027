namespace MasCMS.PageBuilder.Rendering;

/// <summary>
/// Was ein Block beim Ausgeben von der Anwendung braucht. Die Anwendung
/// (MasCMS2027, später evtl. MyCMS2026) implementiert das; die Bibliothek
/// kennt weder Seiten noch Benutzer.
/// </summary>
public interface IBlockRenderContext
{
    /// <summary>Id der Seite, die gerade ausgegeben wird (für aria-current im Menü).</summary>
    string CurrentPageId { get; }

    bool IsPreview { get; }

    MediaRef? GetMedia(string mediaId);

    /// <summary>Ein Menü mit bereits aufgelösten Adressen und Sichtbarkeit.</summary>
    MenuRef? GetMenu(string menuId);

    /// <summary>Wandelt eine gespeicherte Adresse ("/kontakt") in die Ausgabeadresse um (PathBase).</summary>
    string ResolveUrl(string href);

    AccountState Account { get; }
}

public sealed record MediaRef(string Url, int Width, int Height, string Name, string Mime = "")
{
    public bool IsImage => Mime.Length == 0 || Mime.StartsWith("image/", StringComparison.Ordinal);
    public bool IsVideo => Mime.StartsWith("video/", StringComparison.Ordinal);
}

public sealed record MenuRef(string Name, IReadOnlyList<MenuLink> Items);

public sealed record MenuLink(string Label, string Href, bool IsCurrent, bool NewTab, IReadOnlyList<MenuLink> Children);

/// <param name="IsPreview">Vorschau im Editor: Anmelden, Verwaltung und Abmelden werden nur angezeigt, nicht ausgeführt.</param>
public sealed record AccountState(
    bool IsAuthenticated,
    bool CanManage,
    string UserName,
    string LoginUrl,
    string AdminUrl,
    string LogoutUrl,
    bool IsPreview = false);
