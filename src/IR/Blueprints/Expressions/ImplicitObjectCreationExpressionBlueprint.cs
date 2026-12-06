namespace IR.Blueprints.Expressions;

public class ImplicitObjectCreationExpressionBlueprint : ExpressionBlueprint
{
    private readonly List<ExpressionBlueprint> _arguments = [];

    public IReadOnlyList<ExpressionBlueprint> Arguments => _arguments;

    public void AddArgument(ExpressionBlueprint argument)
    {
        ArgumentNullException.ThrowIfNull(argument);
        _arguments.Add(argument);
    }
}
