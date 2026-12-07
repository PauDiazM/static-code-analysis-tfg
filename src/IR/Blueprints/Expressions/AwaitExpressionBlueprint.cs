namespace IR.Blueprints.Expressions;

public class AwaitExpressionBlueprint : ExpressionBlueprint
{
    public AwaitExpressionBlueprint(ExpressionBlueprint operand)
    {
        Operand = operand ?? throw new ArgumentNullException(nameof(operand));
    }

    public ExpressionBlueprint Operand { get; }

    public override IEnumerable<Blueprint> GetChildren()
    {
        yield return Operand;
    }
}
