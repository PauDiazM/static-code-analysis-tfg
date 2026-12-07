using IR.Blueprints.References;

namespace IR.Blueprints.Expressions;

public class ArrayCreationExpressionBlueprint : ExpressionBlueprint
{
    private readonly List<ExpressionBlueprint> _sizeExpressions = [];
    private readonly List<ExpressionBlueprint> _elements = [];

    public ArrayCreationExpressionBlueprint(TypeReference? arrayType)
    {
        ArrayType = arrayType;
        ResultType = arrayType;
    }

    public TypeReference? ArrayType { get; }
    public IReadOnlyList<ExpressionBlueprint> SizeExpressions => _sizeExpressions;
    public IReadOnlyList<ExpressionBlueprint> Elements => _elements;

    public override IEnumerable<Blueprint> GetChildren()
    {
        var seen = new HashSet<Blueprint>(ReferenceEqualityComparer.Instance);

        foreach (ExpressionBlueprint sizeExpression in _sizeExpressions)
        {
            if (seen.Add(sizeExpression))
            {
                yield return sizeExpression;
            }
        }

        foreach (ExpressionBlueprint element in _elements)
        {
            if (seen.Add(element))
            {
                yield return element;
            }
        }
    }

    public void AddSizeExpression(ExpressionBlueprint expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        _sizeExpressions.Add(expression);
    }

    public void AddElement(ExpressionBlueprint element)
    {
        ArgumentNullException.ThrowIfNull(element);
        _elements.Add(element);
    }
}
