using System.Security.Cryptography;
using MasCMS.PageBuilder.Model;
using Microsoft.Extensions.Caching.Memory;

namespace MasCMS2027.Services;

/// <summary>Ein ungespeicherter Stand aus dem Editor, nur für die Vorschau.</summary>
public sealed record PreviewDraft(string UserName, string Kind, string PageId, List<Block> Blocks);

/// <summary>
/// Hält Vorschau-Entwürfe 30 Minuten im Speicher. Der Schlüssel ist zufällig und an den
/// Benutzer gebunden, der ihn erzeugt hat; nichts davon wird gespeichert.
/// </summary>
public sealed class PreviewStore
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);
    private readonly IMemoryCache _cache;

    public PreviewStore(IMemoryCache cache) => _cache = cache;

    public string Put(PreviewDraft draft)
    {
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        _cache.Set("preview:" + key, draft, Lifetime);
        return key;
    }

    public PreviewDraft? Get(string key, string userName)
        => _cache.TryGetValue("preview:" + key, out PreviewDraft? draft) &&
           draft != null && draft.UserName.Equals(userName, StringComparison.OrdinalIgnoreCase)
            ? draft
            : null;
}
