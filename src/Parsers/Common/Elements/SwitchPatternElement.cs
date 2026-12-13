namespace Parsers;

public class SwitchPatternElement() : ParsedElement(ElementKind.SwitchPattern)
{
    private readonly List<ParsedElement> _typeReferences = [];
    private readonly List<ParsedElement> _expressionReferences = [];

    public IReadOnlyList<ParsedElement> TypeReferences => _typeReferences;
    public IReadOnlyList<ParsedElement> ExpressionReferences => _expressionReferences;

    public void AddTypeReference(ParsedElement type)
    {
        ArgumentNullException.ThrowIfNull(type);
        _typeReferences.Add(type);
    }

    public void AddExpressionReference(ParsedElement expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        _expressionReferences.Add(expression);
    }
}
