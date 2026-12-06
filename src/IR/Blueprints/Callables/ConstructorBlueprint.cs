using IR.Blueprints;
using IR.Blueprints.References;

namespace IR.Blueprints.Callables;

public class ConstructorBlueprint : CallableBlueprint, IMember
{
    public ConstructorBlueprint(string name, Guid containerId, TypeReference typeReference)
        : base(name, typeReference)
    {
        ContainerId = containerId != Guid.Empty
            ? containerId
            : throw new ArgumentException("Container ID cannot be empty.", nameof(containerId));
    }

    public Guid ContainerId { get; }
}
