using System.Text;
using System.Text.RegularExpressions;

namespace MasCMS.PageBuilder.Editor;

/// <summary>
/// Beschränkt ein Stylesheet auf einen Bereich, z.B. ".mpb-canvas": aus <c>.btn {…}</c> wird
/// <c>.mpb-canvas .btn {…}</c>, aus <c>:root</c>, <c>html</c> und <c>body</c> der Bereich selbst.
/// So zeigt die Arbeitsfläche des Editors die Blöcke im Theme der Website, ohne die
/// Verwaltungsoberfläche (Bootstrap) zu verändern. @media/@supports werden durchlaufen,
/// andere @-Regeln (@font-face, @keyframes …) bleiben unverändert. Kommentare fallen weg.
/// </summary>
public static partial class CssScoper
{
    public static string Scope(string? css, string scope)
    {
        css ??= "";
        var sb = new StringBuilder(css.Length + 1024);
        var i = 0;
        ScopeBlock(css, ref i, scope, sb, untilClose: false);
        return sb.ToString();
    }

    private static void ScopeBlock(string css, ref int i, string scope, StringBuilder sb, bool untilClose)
    {
        while (i < css.Length)
        {
            SkipWhitespaceAndComments(css, ref i);
            if (i >= css.Length) return;
            if (css[i] == '}')
            {
                i++;
                if (untilClose) return;
                continue; // überzählige Klammer ignorieren
            }

            var start = i;
            var end = FindPreludeEnd(css, i);
            if (end < 0) return;                           // Rest ohne Block: verwerfen
            if (css[end] == '}') { i = end; continue; }   // Unsinn vor einer schliessenden Klammer

            var prelude = css[start..end].Trim();
            if (css[end] == ';')
            {
                // @import, @charset … unverändert übernehmen
                if (prelude.Length > 0) sb.Append(prelude).Append(";\n");
                i = end + 1;
                continue;
            }

            if (IsNestingAtRule(prelude))
            {
                sb.Append(prelude).Append(" {\n");
                i = end + 1;
                ScopeBlock(css, ref i, scope, sb, untilClose: true);
                sb.Append("}\n");
                continue;
            }

            var close = MatchingBrace(css, end);
            var body = css[end..(close + 1)];
            sb.Append(prelude.StartsWith('@') ? prelude : ScopeSelectors(prelude, scope))
              .Append(' ').Append(body).Append('\n');
            i = close + 1;
        }
    }

    private static bool IsNestingAtRule(string prelude)
        => prelude.StartsWith("@media", StringComparison.OrdinalIgnoreCase)
           || prelude.StartsWith("@supports", StringComparison.OrdinalIgnoreCase)
           || prelude.StartsWith("@container", StringComparison.OrdinalIgnoreCase)
           || prelude.StartsWith("@layer", StringComparison.OrdinalIgnoreCase);

    /// <summary>Jeden Selektor der Liste in den Bereich setzen.</summary>
    public static string ScopeSelectors(string selectorList, string scope)
    {
        var parts = SplitTopLevel(selectorList);
        for (var k = 0; k < parts.Count; k++)
        {
            var s = parts[k].Trim();
            if (s.Length == 0) continue;
            var replaced = RootSelector().Replace(s, scope, 1);
            parts[k] = replaced != s ? replaced : scope + " " + s;
        }
        return string.Join(", ", parts.Where(p => p.Trim().Length > 0));
    }

    private static List<string> SplitTopLevel(string s)
    {
        var result = new List<string>();
        var depth = 0;
        var last = 0;
        for (var k = 0; k < s.Length; k++)
        {
            var c = s[k];
            if (c is '(' or '[') depth++;
            else if (c is ')' or ']') depth = Math.Max(0, depth - 1);
            else if (c is '"' or '\'') k = SkipString(s, k);
            else if (c == ',' && depth == 0)
            {
                result.Add(s[last..k]);
                last = k + 1;
            }
        }
        result.Add(s[last..]);
        return result;
    }

    private static void SkipWhitespaceAndComments(string css, ref int i)
    {
        while (i < css.Length)
        {
            if (char.IsWhiteSpace(css[i])) { i++; continue; }
            if (css[i] == '/' && i + 1 < css.Length && css[i + 1] == '*')
            {
                var endComment = css.IndexOf("*/", i + 2, StringComparison.Ordinal);
                i = endComment < 0 ? css.Length : endComment + 2;
                continue;
            }
            return;
        }
    }

    /// <summary>Position von '{', ';' oder '}' nach dem Prelude, -1 wenn keine.</summary>
    private static int FindPreludeEnd(string css, int i)
    {
        var paren = 0;
        for (var k = i; k < css.Length; k++)
        {
            var c = css[k];
            if (c is '"' or '\'') { k = SkipString(css, k); continue; }
            if (c == '/' && k + 1 < css.Length && css[k + 1] == '*')
            {
                var e = css.IndexOf("*/", k + 2, StringComparison.Ordinal);
                if (e < 0) return -1;
                k = e + 1;
                continue;
            }
            if (c == '(') paren++;
            else if (c == ')') paren = Math.Max(0, paren - 1);
            else if (paren == 0 && c is '{' or ';' or '}') return k;
        }
        return -1;
    }

    private static int MatchingBrace(string css, int open)
    {
        var depth = 0;
        for (var k = open; k < css.Length; k++)
        {
            var c = css[k];
            if (c is '"' or '\'') { k = SkipString(css, k); continue; }
            if (c == '/' && k + 1 < css.Length && css[k + 1] == '*')
            {
                var e = css.IndexOf("*/", k + 2, StringComparison.Ordinal);
                if (e < 0) return css.Length - 1;
                k = e + 1;
                continue;
            }
            if (c == '{') depth++;
            else if (c == '}' && --depth == 0) return k;
        }
        return css.Length - 1;
    }

    private static int SkipString(string s, int start)
    {
        var quote = s[start];
        for (var k = start + 1; k < s.Length; k++)
        {
            if (s[k] == '\\') { k++; continue; }
            if (s[k] == quote) return k;
        }
        return s.Length - 1;
    }

    // :root, html, body (auch "html body") am Anfang eines Selektors werden zum Bereich selbst.
    [GeneratedRegex(@"^(?::root|html(?:\s+body)?|body)(?=$|[\s.:#\[>+~])", RegexOptions.IgnoreCase)]
    private static partial Regex RootSelector();
}
