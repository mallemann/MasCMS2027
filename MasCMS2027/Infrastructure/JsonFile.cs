using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace MasCMS2027.Infrastructure;

/// <summary>
/// Lesen und atomares Schreiben von JSON-Dateien.
/// Schreiben: erst in eine temporäre Datei, dann per File.Move(…, overwrite) ersetzen –
/// ein Absturz mitten im Schreiben hinterlässt nie eine halbe Datei.
/// Lesen: entfernt ein UTF-8-BOM (von Hand mit Notepad angelegte Dateien).
/// Das Format ist camelCase wie in der PHP-Version.
/// </summary>
public static class JsonFile
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        // Umlaute lesbar in den Dateien. Die Dateien werden nie direkt in HTML eingebettet.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static T? Read<T>(string path)
    {
        if (!System.IO.File.Exists(path)) return default;
        var bytes = System.IO.File.ReadAllBytes(path);
        var span = bytes.AsSpan();
        if (span.StartsWith(Encoding.UTF8.Preamble)) span = span[3..];
        if (span.IsEmpty) return default;
        return JsonSerializer.Deserialize<T>(span, Options);
    }

    public static async Task WriteAsync<T>(string path, T value)
    {
        var dir = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(dir);
        var tmp = Path.Combine(dir, "." + Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp");
        try
        {
            await using (var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await JsonSerializer.SerializeAsync(stream, value, Options);
                await stream.FlushAsync();
            }
            System.IO.File.Move(tmp, path, overwrite: true);
        }
        finally
        {
            if (System.IO.File.Exists(tmp)) System.IO.File.Delete(tmp);
        }
    }
}
