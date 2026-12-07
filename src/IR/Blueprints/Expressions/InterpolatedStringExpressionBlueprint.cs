namespace IR.Blueprints.Expressions;

public class InterpolatedStringExpressionBlueprint : ExpressionBlueprint
{
    private readonly List<ExpressionBlueprint> _interpolations = [];

    public IReadOnlyList<ExpressionBlueprint> Interpolations => _interpolations;

    public override IEnumerable<Blueprint> GetChildren()
    {
        var seen = new HashSet<Blueprint>(ReferenceEqualityComparer.Instance);

        foreach (ExpressionBlueprint interpolation in _interpolations)
        {
            if (seen.Add(interpolation))
            {
                yield return interpolation;
            }
        }
    }

    public void AddInterpolation(ExpressionBlueprint expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        _interpolations.Add(expression);
    }
}
