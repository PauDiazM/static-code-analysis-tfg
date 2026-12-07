using IR.Blueprints.Callables;

namespace IR.Blueprints.Expressions;

public class InvocationExpressionBlueprint : ExpressionBlueprint
{
    private readonly List<ExpressionBlueprint> _arguments = [];

    public ExpressionBlueprint? Target { get; set; }

    public IReadOnlyList<ExpressionBlueprint> Arguments => _arguments;

    public CallableBlueprint? Callable { get; set; }

    public override IEnumerable<Blueprint> GetChildren()
    {
        if (Target is not null)
        {
            yield return Target;
        }

        foreach (ExpressionBlueprint argument in _arguments)
        {
            if (!ReferenceEquals(argument, Target))
            {
                yield return argument;
            }
        }
    }

    public void AddArgument(ExpressionBlueprint argument)
    {
        ArgumentNullException.ThrowIfNull(argument);

        if (_arguments.Any(existing => ReferenceEquals(existing, argument)))
            throw new ArgumentException(
                "The same expression cannot be added more than once.",
                nameof(argument));

        _arguments.Add(argument);
    }
}
