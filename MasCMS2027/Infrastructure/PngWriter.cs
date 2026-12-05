using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace MasCMS2027.Infrastructure;

/// <summary>Kleiner PNG-Schreiber für das Demo-Bild, ohne System.Drawing (Port von Png.php).</summary>
public static class PngWriter
{
    public static byte[] Encode(int width, int height, Func<int, int, (byte R, byte G, byte B)> pixel)
    {
        var raw = new byte[height * (1 + width * 3)];
        var i = 0;
        for (var y = 0; y < height; y++)
        {
            raw[i++] = 0; // Filter: none
            for (var x = 0; x < width; x++)
            {
                var (r, g, b) = pixel(x, y);
                raw[i++] = r; raw[i++] = g; raw[i++] = b;
            }
        }

        using var compressed = new MemoryStream();
        using (var z = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
            z.Write(raw);

        using var png = new MemoryStream();
        png.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0, 4), width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4, 4), height);
        ihdr[8] = 8;  // Bit-Tiefe
        ihdr[9] = 2;  // RGB
        Chunk(png, "IHDR", ihdr);
        Chunk(png, "IDAT", compressed.ToArray());
        Chunk(png, "IEND", Array.Empty<byte>());
        return png.ToArray();
    }

    /// <summary>Berglandschaft mit Sonne, wie das Demo-Bild der PHP-Version.</summary>
    public static byte[] Workshop(int w = 640, int h = 400) => Encode(w, h, (x, y) =>
    {
        var t = y / (double)Math.Max(1, h - 1);
        (int r, int g, int b) top = (215, 232, 226), bottom = (244, 239, 230);
        var sunX = (int)(w * 0.78); var sunY = (int)(h * 0.28);
        var dx = x - sunX; var dy = y - sunY;
        if (dx * dx + dy * dy < 38 * 38) return (226, 164, 74);
        var ridge = (int)(h * 0.62 - Math.Abs(x - w * 0.42) * 0.55);
        if (y > ridge && x < w * 0.72) return (15, 90, 82);
        var ridge2 = (int)(h * 0.7 - Math.Abs(x - w * 0.68) * 0.42);
        if (y > ridge2) return (19, 62, 58);
        if (y > (int)(h * 0.82)) return (232, 224, 210);
        return ((byte)(top.r + (bottom.r - top.r) * t), (byte)(top.g + (bottom.g - top.g) * t), (byte)(top.b + (bottom.b - top.b) * t));
    });

    /// <summary>Weitere Landschaften für Galerie und Slider der Beispielwebsite (0 = Morgen, 1 = Abend, 2 = Nacht, 3 = Winter).</summary>
    public static byte[] Landscape(int variant, int w = 640, int h = 400)
    {
        var (top, bottom, sun, near, far, ground, sunAt) = (variant % 4) switch
        {
            0 => ((222, 236, 246), (250, 241, 226), (240, 196, 92), (52, 104, 74), (96, 140, 112), (226, 232, 206), 0.22),
            1 => ((245, 180, 140), (252, 226, 196), (214, 92, 60), (86, 54, 66), (140, 88, 92), (238, 210, 180), 0.62),
            2 => ((18, 28, 54), (52, 62, 102), (236, 232, 210), (12, 18, 30), (30, 40, 66), (40, 48, 76), 0.80),
            _ => ((206, 220, 232), (240, 244, 248), (250, 250, 244), (120, 140, 160), (176, 192, 208), (248, 250, 252), 0.35),
        };
        return Encode(w, h, (x, y) =>
        {
            var t = y / (double)Math.Max(1, h - 1);
            var sunX = (int)(w * sunAt); var sunY = (int)(h * 0.3);
            var dx = x - sunX; var dy = y - sunY;
            if (dx * dx + dy * dy < 30 * 30) return ((byte)sun.Item1, (byte)sun.Item2, (byte)sun.Item3);
            var ridge = (int)(h * 0.58 - Math.Abs(x - w * (0.3 + 0.1 * variant)) * 0.5);
            if (y > ridge) return y > (int)(h * 0.86)
                ? ((byte)ground.Item1, (byte)ground.Item2, (byte)ground.Item3)
                : ((byte)far.Item1, (byte)far.Item2, (byte)far.Item3);
            var ridge2 = (int)(h * 0.72 - Math.Abs(x - w * 0.75) * 0.35);
            if (y > ridge2) return ((byte)near.Item1, (byte)near.Item2, (byte)near.Item3);
            return ((byte)(top.Item1 + (bottom.Item1 - top.Item1) * t), (byte)(top.Item2 + (bottom.Item2 - top.Item2) * t), (byte)(top.Item3 + (bottom.Item3 - top.Item3) * t));
        });
    }

    private static void Chunk(Stream s, string type, byte[] data)
    {
        Span<byte> len = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(len, data.Length);
        s.Write(len);
        var typeBytes = Encoding.ASCII.GetBytes(type);
        s.Write(typeBytes);
        s.Write(data);
        var crc = Crc32(typeBytes, data);
        Span<byte> c = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(c, crc);
        s.Write(c);
    }

    private static readonly uint[] Table = BuildTable();

    private static uint[] BuildTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[n] = c;
        }
        return table;
    }

    private static uint Crc32(byte[] a, byte[] b)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var x in a) crc = Table[(crc ^ x) & 0xFF] ^ (crc >> 8);
        foreach (var x in b) crc = Table[(crc ^ x) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }
}
