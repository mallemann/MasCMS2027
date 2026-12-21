using System.Text.Json.Nodes;

namespace MasCMS.PageBuilder.Core;

/// <summary>Ein Listeneintrag mit seinen eingerückten Untereinträgen.</summary>
public sealed record ListItem(string Text, List<ListItem> Children);

/// <summary>
/// Einträge einer Liste mit Ebenen. Gespeichert wird je Eintrag ein Text, die Ebene steht als Tabulatoren
/// davor ("\tUnterpunkt"). Listen ohne Einrückung sehen damit aus wie bisher.
/// Dieselben Regeln (höchste Ebene, keine übersprungene Ebene) stehen in <c>editor.js</c> (fixListLevels).
/// </summary>
public static class ListLevels
{
    /// <summary>Tiefste Ebene (0 = nicht eingerückt), also vier Ebenen.</summary>
    public const int MaxLevel = 3;
    public const int MaxItems = 100;

    /// <summary>Leere Einträge fallen weg, jede Ebene liegt höchstens eine unter dem Eintrag davor.</summary>
    public static JsonArray Normalize(JsonNode? raw)
    {
        var result = new JsonArray();
        if (raw is not JsonArray list) return result;
        var previous = -1;
        foreach (var node in list)
        {
            if (result.Count >= MaxItems) break;
            var value = BlockTree.AsString(node);
            var text = value.Trim();
            if (text.Length == 0) continue;
            if (text.Length > 300) text = text[..300];
            var tabs = value.TakeWhile(c => c == '\t').Count();
            var level = Math.Min(Math.Min(tabs, MaxLevel), previous + 1);
            result.Add(new string('\t', level) + text);
            previous = level;
        }
        return result;
    }

    /// <summary>Verschachtelte Einträge für die Ausgabe.</summary>
    public static List<ListItem> Tree(JsonNode? raw)
    {
        var roots = new List<ListItem>();
        var open = new List<List<ListItem>> { roots }; // open[n] = Liste, in die Einträge der Ebene n kommen
        foreach (var node in Normalize(raw))
        {
            var value = BlockTree.AsString(node);
            var text = value.TrimStart('\t');
            var level = value.Length - text.Length;
            var item = new ListItem(text, []);
            open.RemoveRange(level + 1, open.Count - level - 1);
            open[level].Add(item);
            open.Add(item.Children);
        }
        return roots;
    }
}
