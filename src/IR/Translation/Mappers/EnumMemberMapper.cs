using IR.Blueprints.References;
using IR.Blueprints.Types;
using IR.Blueprints.Variables;
using Parsers;
using Translation.Helpers;

namespace Translation.Mappers;

public class EnumMemberMapper
{
    private readonly ExpressionMapper _expressionMapper;

    public EnumMemberMapper(ExpressionMapper expressionMapper)
    {
        _expressionMapper = expressionMapper
            ?? throw new ArgumentNullException(nameof(expressionMapper));
    }

    public FieldBlueprint Map(
        ParsedElement element,
        CompoundTypeBlueprint container)
    {
        if (element is not DeclarationElement declaration
            || element.Kind != ElementKind.EnumMember)
        {
            throw new ArgumentException(
                "Expected an enum member DeclarationElement.",
                nameof(element));
        }

        var field = new FieldBlueprint(
            declaration.Name,
            container.Id,
            new NamedTypeReference(container.Name));

        foreach (string modifier in declaration.Modifiers)
        {
            field.AddModifier(modifier);
        }

        ParsedElement? equalsValue = declaration.Children.FirstOrDefault(
            child => child.Kind == ElementKind.EqualsValue);
        if (equalsValue is not null)
        {
            ParsedElement value = equalsValue.Children.SingleOrDefault(
                child => ExpressionMapper.IsExpressionKind(child.Kind))
                ?? throw new NotSupportedException(
                    $"The value for enum member '{declaration.Name}' has no supported expression.");

            field.InitialValue = _expressionMapper.Map(value);
        }

        MapperHelper.SetLocation(field, element);
        return field;
    }
}
