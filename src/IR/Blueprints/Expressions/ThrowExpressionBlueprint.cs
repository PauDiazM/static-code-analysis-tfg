namespace IR.Blueprints.Expressions;

public class ThrowExpressionBlueprint : ExpressionBlueprint
{
    public ThrowExpressionBlueprint(ExpressionBlueprint exception)
    {
        Exception = exception ?? throw new ArgumentNullException(nameof(exception));
    }

    public ExpressionBlueprint Exception { get; }

    public override IEnumerable<Blueprint> GetChildren()
    {
        yield return Exception;
    }
}
