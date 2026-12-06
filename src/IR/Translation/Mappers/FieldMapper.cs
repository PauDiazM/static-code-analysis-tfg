using IR.Blueprints.Types;
using IR.Blueprints.Variables;
using Parsers;
using Translation.Helpers;
namespace Translation.Mappers;

public class FieldMapper
{
    private readonly TypeReferenceMapper _typeReferenceMapper;
    private readonly ExpressionMapper _expressionMapper;

    public FieldMapper(
        TypeReferenceMapper typeReferenceMapper,
        ExpressionMapper expressionMapper)
    {
        _typeReferenceMapper = typeReferenceMapper
            ?? throw new ArgumentNullException(nameof(typeReferenceMapper));
        _expressionMapper = expressionMapper
            ?? throw new ArgumentNullException(nameof(expressionMapper));
    }

    public IEnumerable<FieldBlueprint> Map(
        DeclarationElement element,
        CompoundTypeBlueprint container)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(container);

        if (element.Kind != ElementKind.Field)
        {
            throw new ArgumentException(
                "Element must represent a field declaration.",
                nameof(element));
        }

        ParsedElement? variableDeclaration = element.Children
            .FirstOrDefault(child => child.Kind == ElementKind.VariableDeclaration);

        if (variableDeclaration is null)
        {
            yield break;
        }

        ParsedElement typeElement = TypeReferenceMapper.FindTypeElement(
            variableDeclaration);

        foreach (VariableElement variable in GetVariables(variableDeclaration))
        {
            var field = new FieldBlueprint(
                variable.Name,
                container.Id,
                _typeReferenceMapper.Map(typeElement, variable.IsNullable));

            foreach (string modifier in element.Modifiers)
            {
                field.AddModifier(modifier);
            }

            ParsedElement? initializer = variable.Children
                .FirstOrDefault(child => child.Kind == ElementKind.EqualsValue);
            if (initializer is not null)
            {
                ParsedElement? value = initializer.Children
                    .FirstOrDefault(child =>
                        ExpressionMapper.IsExpressionKind(child.Kind));
                if (value is not null)
                {
                    field.InitialValue = _expressionMapper.Map(value);
                }
            }

            MapperHelper.SetLocation(field, element);

            yield return field;
        }
    }

    private static IEnumerable<VariableElement> GetVariables(ParsedElement element)
    {
        foreach (ParsedElement child in element.Children)
        {
            if (child is VariableElement variable)
            {
                yield return variable;
            }
            else
            {
                foreach (VariableElement descendant in GetVariables(child))
                {
                    yield return descendant;
                }
            }
        }
    }
}