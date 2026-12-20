using System.Text.Json;
using MasCMS2027.Infrastructure;

namespace MasCMS2027.Services;

/// <summary>
/// Website-Icon für Browser-Tab und Home-Bildschirm (iPhone, Android). Ein quadratisches PNG,
/// abgelegt als site-icon.png im Datenordner; die Datei selbst ist die einzige Wahrheit (keine
/// Einstellung in site.json). Ohne Icon gilt das mitgelieferte favicon.svg.
/// Ausgeliefert als /site-icon.png und /apple-touch-icon.png, dazu /site.webmanifest für Android.
/// Keine Umrechnung in mehrere Grössen: iOS und Android verkleinern ein grosses PNG selbst.
/// </summary>
public class SiteIconService
{
    public const int MinSize = 180;
    public const int MaxSize = 2048;
    public const int MaxBytes = 2 * 1024 * 1024;

    private readonly string _file;

    public SiteIconService(CmsPaths paths) => _file = paths.File("site-icon.png");

    public string FilePath => _file;

    public bool Exists => File.Exists(_file);

    /// <summary>Kennung für ?v= in Verweisen, damit ein neues Icon sofort geladen wird. Leer ohne Icon.</summary>
    public string Version => Exists ? File.GetLastWriteTimeUtc(_file).Ticks.ToString("x") : "";

    /// <summary>Seitenlänge des gespeicherten Icons (0 ohne Icon).</summary>
    public int Size
    {
        get
        {
            if (!Exists) return 0;
            var head = new byte[32];
            using (var fs = File.OpenRead(_file)) fs.ReadExactly(head, 0, Math.Min(head.Length, (int)fs.Length));
            return ImageInfo.Detect(head)?.Width ?? 0;
        }
    }

    /// <summary>Prüft das Bild: PNG, quadratisch, 180 bis 2048 Pixel, höchstens 2 MB. Gibt die Seitenlänge zurück.</summary>
    public static int Validate(ReadOnlySpan<byte> data)
    {
        if (data.Length > MaxBytes)
            throw new CmsValidationException("Das Icon ist zu gross (höchstens 2 MB).");
        var info = ImageInfo.Detect(data);
        if (info is not { Extension: "png" })
            throw new CmsValidationException("Das Icon muss ein PNG-Bild sein.");
        if (info.Width != info.Height)
            throw new CmsValidationException($"Das Icon muss quadratisch sein (dieses ist {info.Width} × {info.Height} Pixel).");
        if (info.Width < MinSize || info.Width > MaxSize)
            throw new CmsValidationException($"Das Icon muss zwischen {MinSize} und {MaxSize} Pixel gross sein (dieses hat {info.Width} Pixel). Empfohlen: 512 × 512.");
        return info.Width;
    }

    public async Task SaveAsync(byte[] data)
    {
        Validate(data);
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        var tmp = _file + ".tmp";
        await File.WriteAllBytesAsync(tmp, data);
        File.Move(tmp, _file, overwrite: true);
    }

    public void Delete()
    {
        if (Exists) File.Delete(_file);
    }

    /// <summary>
    /// Web-App-Manifest für Android. Adressen relativ zum Manifest, damit es auch unter einem
    /// Unterpfad (masdrive.ch/mascms) stimmt. "browser": Das Symbol öffnet die Website normal im Browser.
    /// </summary>
    public static string Manifest(string siteName, int size, string version)
    {
        var name = string.IsNullOrWhiteSpace(siteName) ? "Website" : siteName.Trim();
        var manifest = new
        {
            name,
            short_name = name,
            start_url = "./",
            scope = "./",
            display = "browser",
            icons = new[]
            {
                new { src = "site-icon.png?v=" + version, sizes = $"{size}x{size}", type = "image/png", purpose = "any" }
            }
        };
        return JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true });
    }
}
