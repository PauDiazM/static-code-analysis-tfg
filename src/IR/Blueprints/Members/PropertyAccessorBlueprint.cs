using IR.Statements;

namespace IR.Members;

public class PropertyAccessorBlueprint : Blueprint
{
    private List<string> _modifiers;

    public PropertyAccessorBlueprint(PropertyAccessorKind accessorKind)
    {
        AccessorKind = accessorKind;
        _modifiers = [];
    }

    public PropertyAccessorKind AccessorKind { get; }

    public BlockStatementBlueprint? Body { get; set; }

    public List<string> Modifiers => _modifiers;

    public void AddModifier(string modifier)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modifier);
        _modifiers.Add(modifier);
    }
}
