using IR.Blueprints.References;

namespace IR.Blueprints.Expressions;

public class CastExpressionBlueprint : ExpressionBlueprint
{
    public CastExpressionBlueprint(
        TypeReference targetType,
        ExpressionBlueprint operand)
    {
        TargetType = targetType ?? throw new ArgumentNullException(nameof(targetType));
        Operand = operand ?? throw new ArgumentNullException(nameof(operand));
        ResultType = targetType;
    }

    public TypeReference TargetType { get; }
    public ExpressionBlueprint Operand { get; }

    public override IEnumerable<Blueprint> GetChildren()
    {
        yield return Operand;
    }
}
