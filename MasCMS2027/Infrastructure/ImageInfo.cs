using System.Buffers.Binary;

namespace MasCMS2027.Infrastructure;

/// <summary>
/// Erkennt JPEG, PNG, GIF und WebP am Dateiinhalt (nicht an der Endung) und liest die Abmessungen.
/// Ohne System.Drawing, damit nichts Windows-spezifisches nötig ist. Kein SVG (kann Skripte enthalten).
/// </summary>
public sealed record ImageInfo(string Mime, string Extension, int Width, int Height)
{
    public static ImageInfo? Detect(ReadOnlySpan<byte> data)
    {
        if (data.Length < 16) return null;

        // PNG: Signatur, danach IHDR mit Breite/Höhe (Big Endian)
        if (data[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }) && data.Length >= 24)
            return Valid(new ImageInfo("image/png", "png",
                BinaryPrimitives.ReadInt32BigEndian(data[16..20]), BinaryPrimitives.ReadInt32BigEndian(data[20..24])));

        // GIF87a / GIF89a: Breite/Höhe Little Endian
        if (data[0] == 'G' && data[1] == 'I' && data[2] == 'F' && data[3] == '8')
            return Valid(new ImageInfo("image/gif", "gif",
                BinaryPrimitives.ReadUInt16LittleEndian(data[6..8]), BinaryPrimitives.ReadUInt16LittleEndian(data[8..10])));

        // WebP: RIFF....WEBP
        if (data[..4].SequenceEqual("RIFF"u8) && data[8..12].SequenceEqual("WEBP"u8) && data.Length >= 30)
            return Valid(WebP(data));

        // JPEG: FF D8, dann Segmente bis zu einem SOF-Marker
        if (data[0] == 0xFF && data[1] == 0xD8)
            return Valid(Jpeg(data));

        return null;
    }

    private static ImageInfo? Valid(ImageInfo? info)
        => info is { Width: > 0 and <= 20000, Height: > 0 and <= 20000 } ? info : null;

    private static ImageInfo? WebP(ReadOnlySpan<byte> d)
    {
        var chunk = d[12..16];
        if (chunk.SequenceEqual("VP8X"u8))
        {
            var w = 1 + (d[24] | d[25] << 8 | d[26] << 16);
            var h = 1 + (d[27] | d[28] << 8 | d[29] << 16);
            return new ImageInfo("image/webp", "webp", w, h);
        }
        if (chunk.SequenceEqual("VP8 "u8) && d.Length >= 30)
        {
            var w = BinaryPrimitives.ReadUInt16LittleEndian(d[26..28]) & 0x3FFF;
            var h = BinaryPrimitives.ReadUInt16LittleEndian(d[28..30]) & 0x3FFF;
            return new ImageInfo("image/webp", "webp", w, h);
        }
        if (chunk.SequenceEqual("VP8L"u8) && d.Length >= 25 && d[20] == 0x2F)
        {
            var b = BinaryPrimitives.ReadUInt32LittleEndian(d[21..25]);
            var w = (int)(b & 0x3FFF) + 1;
            var h = (int)((b >> 14) & 0x3FFF) + 1;
            return new ImageInfo("image/webp", "webp", w, h);
        }
        return null;
    }

    private static ImageInfo? Jpeg(ReadOnlySpan<byte> d)
    {
        var i = 2;
        while (i + 9 < d.Length)
        {
            if (d[i] != 0xFF) { i++; continue; }
            var marker = d[i + 1];
            if (marker == 0xFF) { i++; continue; }
            if (marker is 0xD8 or 0x01 || marker is >= 0xD0 and <= 0xD7) { i += 2; continue; }
            var length = BinaryPrimitives.ReadUInt16BigEndian(d[(i + 2)..(i + 4)]);
            var isSof = marker is >= 0xC0 and <= 0xCF && marker is not (0xC4 or 0xC8 or 0xCC);
            if (isSof)
            {
                var h = BinaryPrimitives.ReadUInt16BigEndian(d[(i + 5)..(i + 7)]);
                var w = BinaryPrimitives.ReadUInt16BigEndian(d[(i + 7)..(i + 9)]);
                return new ImageInfo("image/jpeg", "jpg", w, h);
            }
            if (length < 2) return null;
            i += 2 + length;
        }
        return null;
    }
}
