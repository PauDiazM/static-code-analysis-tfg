namespace IR.Blueprints.Expressions;

public class ArrayInitializerExpressionBlueprint : ExpressionBlueprint
{
    private readonly List<ExpressionBlueprint> _elements = [];

    public IReadOnlyList<ExpressionBlueprint> Elements => _elements;

    public void AddElement(ExpressionBlueprint element)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (_elements.Any(existing => ReferenceEquals(existing, element)))
        {
            throw new ArgumentException(
                "The same element cannot be added more than once.",
                nameof(element));
        }

        _elements.Add(element);
    }
}
