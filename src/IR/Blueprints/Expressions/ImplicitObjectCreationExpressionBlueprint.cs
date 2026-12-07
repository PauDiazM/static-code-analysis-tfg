namespace IR.Blueprints.Expressions;

public class ImplicitObjectCreationExpressionBlueprint : ExpressionBlueprint
{
    private readonly List<ExpressionBlueprint> _arguments = [];

    public IReadOnlyList<ExpressionBlueprint> Arguments => _arguments;

    public override IEnumerable<Blueprint> GetChildren()
    {
        var seen = new HashSet<Blueprint>(ReferenceEqualityComparer.Instance);

        foreach (ExpressionBlueprint argument in _arguments)
        {
            if (seen.Add(argument))
            {
                yield return argument;
            }
        }
    }

    public void AddArgument(ExpressionBlueprint argument)
    {
        ArgumentNullException.ThrowIfNull(argument);
        _arguments.Add(argument);
    }
}
