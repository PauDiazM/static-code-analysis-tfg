using IR.Blueprints;
using IR.Blueprints.References;

namespace IR.Blueprints.Expressions;

public abstract class ExpressionBlueprint : Blueprint
{
    protected ExpressionBlueprint()
    {
    }

    public TypeReference? ResultType { get; set; }
}