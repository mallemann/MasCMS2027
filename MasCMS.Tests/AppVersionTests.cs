using MasCMS2027.Infrastructure;

namespace MasCMS.Tests;

/// <summary>Versionsanzeige in der Verwaltung.</summary>
public class AppVersionTests
{
    [Fact]
    public void Version_ist_drei_Zahlen_ohne_Commit()
    {
        Assert.Matches(@"^\d+\.\d+\.\d+$", AppVersion.Current);
    }

    [Fact]
    public void Version_entspricht_dem_Projekt()
    {
        var csproj = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "MasCMS2027", "MasCMS2027.csproj"));
        var m = System.Text.RegularExpressions.Regex.Match(csproj, "<Version>([^<]+)</Version>");
        Assert.True(m.Success);
        Assert.Equal(m.Groups[1].Value, AppVersion.Current);
    }
}
