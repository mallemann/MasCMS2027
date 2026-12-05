using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace MasCMS.PageBuilder.Core;

/// <summary>
/// Kurze IDs mit Präfix wie in der PHP-Version: b_ (Block), p_ (Seite), m_ (Medium),
/// n_ (Menü), i_ (Menüeintrag). 12 Hex-Zeichen, geprüft werden 8 bis 24.
/// </summary>
public static partial class CmsIds
{
    public static string New(string prefix)
        => prefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)).ToLowerInvariant();

    public static bool IsValid(string? value, string prefix)
        => !string.IsNullOrEmpty(value)
           && value.StartsWith(prefix, StringComparison.Ordinal)
           && HexPart().IsMatch(value.AsSpan(prefix.Length).ToString());

    [GeneratedRegex("^[a-f0-9]{8,24}$")]
    private static partial Regex HexPart();
}
