using System.Reflection;

namespace MasCMS2027.Infrastructure;

/// <summary>
/// Laufende Programmversion, z.B. "1.4.1". Kommt aus &lt;Version&gt; in MasCMS2027.csproj
/// (dieselbe Zahl wie der Release-Tag v&lt;Version&gt;). Angezeigt nur in der Verwaltung.
/// </summary>
public static class AppVersion
{
    public static string Current { get; } = Read();

    private static string Read()
    {
        var info = typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        // Das SDK hängt "+<Commit>" an, wenn beim Build ein Git-Repository da ist.
        var v = info?.Split('+')[0];
        return string.IsNullOrWhiteSpace(v) ? typeof(AppVersion).Assembly.GetName().Version?.ToString(3) ?? "" : v;
    }
}
