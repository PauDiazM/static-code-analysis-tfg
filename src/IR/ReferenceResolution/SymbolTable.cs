using IR.Blueprints;

namespace IR.ReferenceResolution;

public class SymbolTable
{
    private readonly Dictionary<SymbolKey, Blueprint> _symbols = new();

    private readonly Dictionary<string, List<SymbolKey>> _nameToKeysMap = new();

    public bool TryAdd(SymbolKey key, Blueprint blueprint)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(blueprint);

        if (!_symbols.TryAdd(key, blueprint))
            return false;

        if (!_nameToKeysMap.TryGetValue(key.Name, out var keys))
        {
            keys = new List<SymbolKey>();
            _nameToKeysMap.Add(key.Name, keys);
        }

        keys.Add(key);
        return true;
    }

    public void Clear()
    {
        _symbols.Clear();
        _nameToKeysMap.Clear();
    }

    public Blueprint? Resolve(SymbolKey key)
    {
        ArgumentNullException.ThrowIfNull(key);

        return _symbols.TryGetValue(key, out var blueprint)
            ? blueprint
            : null;
    }

    public TBlueprint? ResolveReference<TBlueprint>(
    string name,
    string[]? namespaces = null)
    where TBlueprint : Blueprint
    {
        if (!_nameToKeysMap.TryGetValue(name, out var keys))
            return null;

        foreach (var key in keys)
        {
            if (namespaces != null && !namespaces.Contains(key.Namespace))
                continue;

            if (_symbols[key] is TBlueprint typedBlueprint)
                return typedBlueprint;
        }

        return null;
    }

    public Blueprint? ResolveReference(
    string name,
    Type blueprintType,
    string[]? namespaces = null)
    {
        if (!_nameToKeysMap.TryGetValue(name, out var keys))
            return null;

        foreach (var key in keys)
        {
            if (namespaces != null && !namespaces.Contains(key.Namespace))
                continue;

            if (blueprintType.IsInstanceOfType(_symbols[key]))
                return _symbols[key];
        }

        return null;
    }

    public IEnumerable<Blueprint> Values => _symbols.Values;
}