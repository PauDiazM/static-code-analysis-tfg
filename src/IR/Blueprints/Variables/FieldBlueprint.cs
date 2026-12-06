using IR.Blueprints;
using IR.Blueprints.References;

namespace IR.Blueprints.Variables;

public class FieldBlueprint : VariableBlueprint, IMember
{
    public FieldBlueprint(string name, Guid containerId, TypeReference type)
        : base(name, type)
    {
        ContainerId = containerId != Guid.Empty
            ? containerId
            : throw new ArgumentException("Container ID cannot be empty.", nameof(containerId));
    }

    public Guid ContainerId { get; }
}
