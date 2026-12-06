using IR.Blueprints.References;

namespace IR.Blueprints.Variables;

public class LocalVariableBlueprint : VariableBlueprint
{
    public LocalVariableBlueprint(string name, TypeReference type)
        : base(name, type)
    {
    }
}
