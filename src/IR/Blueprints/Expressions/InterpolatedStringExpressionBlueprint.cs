namespace IR.Blueprints.Expressions;

public class InterpolatedStringExpressionBlueprint : ExpressionBlueprint
{
    private readonly List<ExpressionBlueprint> _interpolations = [];

    public IReadOnlyList<ExpressionBlueprint> Interpolations => _interpolations;

    public void AddInterpolation(ExpressionBlueprint expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        _interpolations.Add(expression);
    }
}
