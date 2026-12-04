namespace IR.Expressions;

public class AwaitExpressionBlueprint : ExpressionBlueprint
{
    public AwaitExpressionBlueprint(ExpressionBlueprint operand)
    {
        Operand = operand ?? throw new ArgumentNullException(nameof(operand));
    }

    public ExpressionBlueprint Operand { get; }
}
