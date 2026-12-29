using IR.Blueprints.Types;

namespace IR.Blueprints.References;

public class NamedTypeReference : TypeReference
{
    public NamedTypeReference(string name, string? @namespace = null)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
    }

    public string Name { get; }

    public CompoundTypeBlueprint? ResolvedType { get; set; }

    public override string PrintType()
    {
        return $"{Name}{(IsNullable ? "?" : "")}";
    }
}
