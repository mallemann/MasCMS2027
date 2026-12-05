using System.Text.Json.Nodes;
using MasCMS.PageBuilder.Model;

namespace MasCMS.PageBuilder.Core;

/// <summary>
/// Ein Blocktyp. Beschreibt Felder und Vorgaben für Editor und Prüfung und nennt
/// das Razor-Partial, das den Block ausgibt. Neue Typen werden per DI registriert:
/// <c>services.AddSingleton&lt;IBlockType, MeinBlock&gt;()</c>.
/// Ein Typ mit gleicher <see cref="Id"/>, der später registriert wird, ersetzt den mitgelieferten.
/// </summary>
public interface IBlockType
{
    string Id { get; }
    string Label { get; }
    string Description { get; }

    /// <summary>Gruppe in der Blockpalette (Inhalt, Medien, Layout, Navigation).</summary>
    string Category { get; }

    /// <summary>Bootstrap-Icons-Name ohne Präfix, z.B. "type-h1".</summary>
    string Icon { get; }

    int Order { get; }
    IReadOnlyList<FieldDef> Fields { get; }

    /// <summary>Neue, unabhängige Vorgabewerte für einen frisch eingefügten Block.</summary>
    JsonObject CreateDefaults();

    bool IsContainer { get; }

    /// <summary>
    /// Feld, das die Anzahl Slots bestimmt. "columns" ist eine Zahl,
    /// jedes andere Feld ist eine Liste von Beschriftungen (ein Slot je Eintrag).
    /// </summary>
    string? SlotSource { get; }

    /// <summary>Pfad des Razor-Partials, das den Block ausgibt (Modell: <see cref="Rendering.BlockView"/>).</summary>
    string PartialPath { get; }

    /// <summary>Braucht auf der Website das kleine Skript <c>blocks.js</c> (z.B. Galerie, Slider).</summary>
    bool NeedsScript { get; }
}

/// <summary>Basisklasse mit sinnvollen Vorgaben, analog AbstractBlock in der PHP-Version.</summary>
public abstract class BlockTypeBase : IBlockType
{
    public abstract string Id { get; }
    public abstract string Label { get; }
    public virtual string Description => "";
    public virtual string Category => "Inhalt";
    public virtual string Icon => "square";
    public virtual int Order => 100;
    public virtual IReadOnlyList<FieldDef> Fields => Array.Empty<FieldDef>();
    public virtual JsonObject CreateDefaults() => new();
    public virtual bool IsContainer => false;
    public virtual string? SlotSource => null;
    public virtual string PartialPath => $"/Views/Shared/MasBlocks/_{Id}.cshtml";
    public virtual bool NeedsScript => false;
}
