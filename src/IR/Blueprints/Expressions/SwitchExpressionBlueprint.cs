using IR.Blueprints.References;

namespace IR.Blueprints.Expressions;

public class SwitchExpressionArmBlueprint : Blueprint
{
    private readonly List<TypeReference> _patternTypes = [];
    private readonly List<ExpressionBlueprint> _patternExpressions = [];

    public SwitchExpressionArmBlueprint(
        string pattern,
        ExpressionBlueprint? guard,
        ExpressionBlueprint value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pattern);
        Pattern = pattern;
        Guard = guard;
        Value = value ?? throw new ArgumentNullException(nameof(value));
    }

    public string Pattern { get; }
    public IReadOnlyList<TypeReference> PatternTypes => _patternTypes.AsReadOnly();
    public IReadOnlyList<ExpressionBlueprint> PatternExpressions => _patternExpressions.AsReadOnly();
    public ExpressionBlueprint? Guard { get; }
    public ExpressionBlueprint Value { get; }

    public void AddPatternType(TypeReference type)
    {
        ArgumentNullException.ThrowIfNull(type);
        _patternTypes.Add(type);
    }

    public void AddPatternExpression(ExpressionBlueprint expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        _patternExpressions.Add(expression);
    }

    public override IEnumerable<Blueprint> GetChildren()
    {
        foreach (ExpressionBlueprint expression in _patternExpressions)
        {
            yield return expression;
        }

        if (Guard is not null)
        {
            yield return Guard;
        }

        if (!ReferenceEquals(Value, Guard))
        {
            yield return Value;
        }
    }
}

public class SwitchExpressionBlueprint : ExpressionBlueprint
{
    private readonly List<SwitchExpressionArmBlueprint> _arms = [];

    public SwitchExpressionBlueprint(ExpressionBlueprint expression)
    {
        Expression = expression ?? throw new ArgumentNullException(nameof(expression));
    }

    public ExpressionBlueprint Expression { get; }
    public IReadOnlyList<SwitchExpressionArmBlueprint> Arms => _arms.AsReadOnly();

    public void AddArm(SwitchExpressionArmBlueprint arm)
    {
        ArgumentNullException.ThrowIfNull(arm);

        if (_arms.Any(existing => ReferenceEquals(existing, arm)))
        {
            throw new ArgumentException("The same arm cannot be added more than once.", nameof(arm));
        }

        _arms.Add(arm);
    }

    public override IEnumerable<Blueprint> GetChildren()
    {
        yield return Expression;

        foreach (SwitchExpressionArmBlueprint arm in _arms)
        {
            yield return arm;
        }
    }
}
