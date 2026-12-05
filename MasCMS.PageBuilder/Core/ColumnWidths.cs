namespace MasCMS.PageBuilder.Core;

/// <summary>
/// Spaltenbreiten einer Row in ganzen Prozent: jede Spalte mindestens <see cref="Min"/> %, Summe genau 100.
/// Dieselben Regeln gelten im Editor (editor.js, <c>normalizeWidths</c>).
/// </summary>
public static class ColumnWidths
{
    public const int Min = 5;
    public const int MaxColumns = 6;

    /// <summary>Gleich breite Spalten. Rundungsreste gehen an die vorderen Spalten (6 → 17,17,17,17,16,16).</summary>
    public static int[] Equal(int count)
    {
        count = Math.Clamp(count, 1, MaxColumns);
        var result = new int[count];
        for (var i = 0; i < count; i++)
            result[i] = 100 / count + (i < 100 % count ? 1 : 0);
        return result;
    }

    /// <summary>
    /// Bringt beliebige Werte in Form: falsche Anzahl ergibt gleich breite Spalten,
    /// sonst jede Spalte auf mindestens 5 % und die Summe auf 100 % (anteilig, Rest an die letzte Spalte).
    /// </summary>
    public static int[] Normalize(IReadOnlyList<int>? values, int count)
    {
        count = Math.Clamp(count, 1, MaxColumns);
        if (values is null || values.Count != count || values.Any(v => v <= 0)) return Equal(count);
        if (count == 1) return [100];

        var max = 100 - Min * (count - 1);
        var w = values.Select(v => Math.Clamp(v, Min, max)).ToArray();
        var sum = w.Sum();
        if (sum != 100)
        {
            w = w.Select(v => Math.Max(Min, (int)Math.Round(v * 100.0 / sum, MidpointRounding.AwayFromZero))).ToArray();
        }

        // Rest ausgleichen: zuerst an der letzten Spalte, reicht das nicht, an der jeweils breitesten.
        var diff = 100 - w.Sum();
        var last = count - 1;
        var step = Math.Clamp(diff, Min - w[last], max - w[last]);
        w[last] += step;
        diff -= step;
        while (diff != 0)
        {
            var i = diff > 0 ? Array.IndexOf(w, w.Min()) : Array.IndexOf(w, w.Max());
            var room = diff > 0 ? max - w[i] : w[i] - Min;
            if (room <= 0) return Equal(count);
            var move = Math.Min(Math.Abs(diff), room) * Math.Sign(diff);
            w[i] += move;
            diff -= move;
        }
        return w;
    }
}
