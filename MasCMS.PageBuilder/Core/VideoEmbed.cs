using System.Text.RegularExpressions;

namespace MasCMS.PageBuilder.Core;

/// <summary>
/// Eingebettetes Video von YouTube oder Vimeo. Erkennt die üblichen Links (auch einen kopierten
/// Einbettungscode) und baut daraus selbst die Player-Adresse: in die Seite gelangen nur
/// die geprüfte Video-Id und die Startzeit, nie die eingegebene Adresse.
/// Dieselben Regeln stehen in <c>editor.js</c> (parseVideoUrl).
/// </summary>
public sealed partial record VideoEmbed(string Provider, string Id, string Hash, int Start, bool Portrait)
{
    public const string YouTube = "YouTube";
    public const string Vimeo = "Vimeo";

    /// <summary>Liest einen Link oder Einbettungscode. Null, wenn kein Video erkannt wird.</summary>
    public static VideoEmbed? Parse(string? input)
    {
        var text = (input ?? "").Trim();
        if (text.Length is 0 or > 5000) return null;

        // Einbettungscode: nur die Adresse aus src="…" zählt.
        if (text.Contains("<iframe", StringComparison.OrdinalIgnoreCase))
        {
            var src = IframeSrc().Match(text);
            if (!src.Success) return null;
            text = src.Groups[1].Value.Replace("&amp;", "&").Trim();
        }
        if (text.StartsWith("//")) text = "https:" + text;
        else if (!text.Contains("://")) text = "https://" + text;

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) return null;
        var host = uri.Host.ToLowerInvariant();
        foreach (var prefix in new[] { "www.", "m.", "music." })
            if (host.StartsWith(prefix, StringComparison.Ordinal)) { host = host[prefix.Length..]; break; }
        var parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);

        switch (host)
        {
            case "youtu.be":
                return FromYouTube(parts.ElementAtOrDefault(0), uri, false);
            case "youtube.com" or "youtube-nocookie.com":
                var kind = parts.ElementAtOrDefault(0);
                return kind switch
                {
                    "watch" => FromYouTube(Param(uri.Query, "v"), uri, false),
                    "embed" or "live" or "v" => FromYouTube(parts.ElementAtOrDefault(1), uri, false),
                    "shorts" => FromYouTube(parts.ElementAtOrDefault(1), uri, true),
                    _ => null
                };
            case "vimeo.com" or "player.vimeo.com":
                // vimeo.com/123, vimeo.com/123/hash (nicht gelistet), vimeo.com/channels/x/123, player.vimeo.com/video/123?h=hash
                var index = Array.FindIndex(parts, p => VimeoId().IsMatch(p));
                if (index < 0) return null;
                var hash = Param(uri.Query, "h");
                if (hash.Length == 0) hash = parts.ElementAtOrDefault(index + 1) ?? "";
                return new VideoEmbed(Vimeo, parts[index], VimeoHash().IsMatch(hash) ? hash : "", StartTime(uri), false);
            default:
                return null;
        }
    }

    /// <summary>Adresse des Videos beim Anbieter, einheitlich geschrieben (so wird sie gespeichert).</summary>
    public string PageUrl => Provider == Vimeo
        ? $"https://vimeo.com/{Id}{(Hash.Length > 0 ? "/" + Hash : "")}{(Start > 0 ? $"#t={Start}s" : "")}"
        : Portrait
            ? $"https://www.youtube.com/shorts/{Id}{(Start > 0 ? $"?t={Start}" : "")}"
            : $"https://www.youtube.com/watch?v={Id}{(Start > 0 ? $"&t={Start}" : "")}";

    /// <summary>Adresse für das iframe, in der datensparsamen Variante des Anbieters (youtube-nocookie, Vimeo dnt).</summary>
    public string PlayerUrl(bool loop)
    {
        var query = new List<string>();
        if (Provider == Vimeo)
        {
            if (Hash.Length > 0) query.Add("h=" + Hash);
            query.Add("dnt=1");
            if (loop) query.Add("loop=1");
            return $"https://player.vimeo.com/video/{Id}?{string.Join('&', query)}{(Start > 0 ? $"#t={Start}s" : "")}";
        }
        query.Add("rel=0");
        if (Start > 0) query.Add("start=" + Start);
        // YouTube wiederholt ein einzelnes Video nur, wenn es zugleich als Playlist angegeben ist.
        if (loop) query.Add($"loop=1&playlist={Id}");
        return $"https://www.youtube-nocookie.com/embed/{Id}?{string.Join('&', query)}";
    }

    private static VideoEmbed? FromYouTube(string? id, Uri uri, bool portrait)
        => id is not null && YouTubeId().IsMatch(id) ? new VideoEmbed(YouTube, id, "", StartTime(uri), portrait) : null;

    /// <summary>Startzeit in Sekunden aus t= oder start= (90, 90s, 1m30s, 1h2m3s), auch nach «#».</summary>
    private static int StartTime(Uri uri)
    {
        var value = Param(uri.Query, "t");
        if (value.Length == 0) value = Param(uri.Query, "start");
        if (value.Length == 0) value = Param(uri.Fragment, "t");
        var m = TimePattern().Match(value);
        if (value.Length == 0 || !m.Success) return 0;
        int Part(int group) => m.Groups[group].Success ? int.Parse(m.Groups[group].Value) : 0;
        return Part(1) * 3600 + Part(2) * 60 + Part(3);
    }

    private static string Param(string query, string name)
    {
        foreach (var pair in query.TrimStart('?', '#').Split('&'))
        {
            var eq = pair.IndexOf('=');
            if (eq > 0 && pair[..eq] == name) return pair[(eq + 1)..];
        }
        return "";
    }

    [GeneratedRegex("<iframe[^>]*?\\ssrc\\s*=\\s*[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase)]
    private static partial Regex IframeSrc();

    [GeneratedRegex(@"^[A-Za-z0-9_-]{11}\z")]
    private static partial Regex YouTubeId();

    [GeneratedRegex(@"^[0-9]{5,12}\z")]
    private static partial Regex VimeoId();

    [GeneratedRegex(@"^[0-9a-f]{6,20}\z")]
    private static partial Regex VimeoHash();

    [GeneratedRegex(@"^(?:([0-9]{1,2})h)?(?:([0-9]{1,3})m)?(?:([0-9]{1,5})s?)?\z")]
    private static partial Regex TimePattern();
}
