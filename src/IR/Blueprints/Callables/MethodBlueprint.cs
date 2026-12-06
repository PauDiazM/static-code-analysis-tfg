using IR.Blueprints;
using IR.Blueprints.References;

namespace IR.Blueprints.Callables;

public class MethodBlueprint : CallableBlueprint, IMember
{
    public MethodBlueprint(string name, Guid containerId, TypeReference returnType)
        : base(name, returnType)
    {
        ContainerId = containerId != Guid.Empty
            ? containerId
            : throw new ArgumentException("Container ID cannot be empty.", nameof(containerId));
    }

    public Guid ContainerId { get; }

}
