namespace IR.Blueprints.Expressions;

public class ConditionalAccessExpressionBlueprint : ExpressionBlueprint
{
    public ConditionalAccessExpressionBlueprint(
        ExpressionBlueprint receiver,
        ExpressionBlueprint whenNotNull)
    {
        Receiver = receiver ?? throw new ArgumentNullException(nameof(receiver));
        WhenNotNull = whenNotNull ?? throw new ArgumentNullException(nameof(whenNotNull));
    }

    public ExpressionBlueprint Receiver { get; }
    public ExpressionBlueprint WhenNotNull { get; }
}
