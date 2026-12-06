using IR.Blueprints.Expressions;
using IR.Blueprints.Variables;
using Parsers;
using Translation.Helpers;

namespace Translation.Mappers;

public class LocalVariableMapper
{
    private readonly TypeReferenceMapper _typeReferenceMapper;
    private readonly ExpressionMapper _expressionMapper;

    public LocalVariableMapper(
        TypeReferenceMapper typeReferenceMapper,
        ExpressionMapper expressionMapper)
    {
        _typeReferenceMapper = typeReferenceMapper
            ?? throw new ArgumentNullException(nameof(typeReferenceMapper));
        _expressionMapper = expressionMapper
            ?? throw new ArgumentNullException(nameof(expressionMapper));
    }

    public LocalVariableBlueprint Map(
        VariableElement element,
        ParsedElement typeElement,
        IEnumerable<string>? modifiers = null)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(typeElement);

        var blueprint = new LocalVariableBlueprint(
            element.Name,
            _typeReferenceMapper.Map(typeElement, element.IsNullable));

        if (modifiers is not null)
        {
            foreach (string modifier in modifiers)
            {
                blueprint.AddModifier(modifier);
            }
        }

        ParsedElement? initializer = element.Children.FirstOrDefault(
            child => child.Kind == ElementKind.EqualsValue);
        if (initializer is not null)
        {
            ParsedElement expression = initializer.Children.SingleOrDefault(
                child => ExpressionMapper.IsExpressionKind(child.Kind))
                ?? throw new NotSupportedException(
                    $"The initializer for '{element.Name}' has no supported expression.");

            ExpressionBlueprint initialValue = _expressionMapper.Map(expression);
            if (initialValue is ArrayInitializerExpressionBlueprint)
            {
                initialValue.ResultType = blueprint.Type;
            }

            blueprint.InitialValue = initialValue;
        }

        MapperHelper.SetLocation(blueprint, element);
        return blueprint;
    }
}
