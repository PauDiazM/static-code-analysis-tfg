using IR.Blueprints.References;

namespace IR.Blueprints.Callables;

public class FunctionBlueprint : CallableBlueprint
{
    public FunctionBlueprint(string name, TypeReference returnType)
        : base(name, returnType)
    {
    }
}
