using MasCMS.PageBuilder;
using MasCMS.PageBuilder.Core;
using MasCMS2027.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace MasCMS.Tests;

/// <summary>Temporärer Datenordner je Test, Themes aus dem Web-Projekt.</summary>
public sealed class TempCms : IDisposable
{
    public TempCms()
    {
        var root = Path.Combine(Path.GetTempPath(), "mascms-tests", Guid.NewGuid().ToString("N"));
        // Die Themes liegen dank ProjectReference im Ausgabeordner des Testprojekts.
        Paths = new CmsPaths(Path.Combine(root, "data"), Path.Combine(AppContext.BaseDirectory, "Themes"));
        Root = root;

        var services = new ServiceCollection().AddMasPageBuilder().BuildServiceProvider();
        Registry = services.GetRequiredService<BlockRegistry>();
        Tree = services.GetRequiredService<BlockTree>();
    }

    public string Root { get; }
    public CmsPaths Paths { get; }
    public BlockRegistry Registry { get; }
    public BlockTree Tree { get; }

    public void Dispose()
    {
        try { Directory.Delete(Root, recursive: true); } catch { /* Testordner, egal */ }
    }
}
