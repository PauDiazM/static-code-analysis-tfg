using IR.Blueprints;

namespace IR.ReferenceResolution;

public class SymbolTable
{
    private readonly Dictionary<SymbolKey, Blueprint> _symbols = new();

    public bool TryAdd(SymbolKey key, Blueprint blueprint)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(blueprint);

        return _symbols.TryAdd(key, blueprint);
    }

    public void Clear()
    {
        _symbols.Clear();
    }

    public Blueprint? Resolve(SymbolKey key)
    {
        ArgumentNullException.ThrowIfNull(key);

        return _symbols.TryGetValue(key, out var blueprint)
            ? blueprint
            : null;
    }
}