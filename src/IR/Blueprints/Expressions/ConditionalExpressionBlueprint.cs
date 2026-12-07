namespace IR.Blueprints.Expressions;

public class ConditionalExpressionBlueprint : ExpressionBlueprint
{
    public ConditionalExpressionBlueprint(
        ExpressionBlueprint condition,
        ExpressionBlueprint whenTrue,
        ExpressionBlueprint whenFalse)
    {
        Condition = condition ?? throw new ArgumentNullException(nameof(condition));
        WhenTrue = whenTrue ?? throw new ArgumentNullException(nameof(whenTrue));
        WhenFalse = whenFalse ?? throw new ArgumentNullException(nameof(whenFalse));
    }

    public ExpressionBlueprint Condition { get; }
    public ExpressionBlueprint WhenTrue { get; }
    public ExpressionBlueprint WhenFalse { get; }

    public override IEnumerable<Blueprint> GetChildren()
    {
        yield return Condition;

        if (!ReferenceEquals(WhenTrue, Condition))
        {
            yield return WhenTrue;
        }

        if (!ReferenceEquals(WhenFalse, Condition) &&
            !ReferenceEquals(WhenFalse, WhenTrue))
        {
            yield return WhenFalse;
        }
    }
}
