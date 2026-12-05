namespace MasCMS.PageBuilder.Core;

/// <summary>Alle registrierten Blocktypen. Bei gleicher Id gewinnt die zuletzt registrierte.</summary>
public sealed class BlockRegistry
{
    private readonly Dictionary<string, IBlockType> _types;

    public BlockRegistry(IEnumerable<IBlockType> types)
    {
        _types = new Dictionary<string, IBlockType>(StringComparer.Ordinal);
        foreach (var type in types)
            _types[type.Id] = type;
        All = _types.Values.OrderBy(t => t.Order).ThenBy(t => t.Label, StringComparer.CurrentCulture).ToList();
    }

    public IReadOnlyList<IBlockType> All { get; }

    public bool Has(string id) => _types.ContainsKey(id);

    public IBlockType? Get(string id) => _types.TryGetValue(id, out var t) ? t : null;
}
