using IR.Blueprints.Members;
using IR.Blueprints.Types;
using Parsers;
using Translation.Helpers;

namespace Translation.Mappers;

public class PropertyMapper
{
    private readonly TypeReferenceMapper _typeReferenceMapper;
    private readonly PropertyAccessorMapper _accessorMapper;
    private readonly ExpressionMapper _expressionMapper;

    public PropertyMapper(
        TypeReferenceMapper typeReferenceMapper,
        PropertyAccessorMapper accessorMapper,
        ExpressionMapper expressionMapper)
    {
        _typeReferenceMapper = typeReferenceMapper
            ?? throw new ArgumentNullException(nameof(typeReferenceMapper));

        _accessorMapper = accessorMapper
            ?? throw new ArgumentNullException(nameof(accessorMapper));
        _expressionMapper = expressionMapper
            ?? throw new ArgumentNullException(nameof(expressionMapper));
    }

    public PropertyBlueprint Map(
        PropertyElement element,
        CompoundTypeBlueprint container)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(container);

        var property = new PropertyBlueprint(
            element.Name,
            container.Id,
            _typeReferenceMapper.Map(
                TypeReferenceMapper.FindTypeElement(element),
                element.IsNullable));

        foreach (string modifier in element.Modifiers)
        {
            property.AddModifier(modifier);
        }

        ParsedElement? initializer = element.Children
            .FirstOrDefault(child => child.Kind == ElementKind.EqualsValue);
        if (initializer is not null)
        {
            ParsedElement? value = initializer.Children
                .FirstOrDefault(child =>
                    ExpressionMapper.IsExpressionKind(child.Kind));
            if (value is not null)
            {
                property.InitialValue = _expressionMapper.Map(value);
            }
        }

        foreach (AccessorElement accessor in GetAccessors(element))
        {
            PropertyAccessorBlueprint accessorBlueprint =
                _accessorMapper.Map(accessor);

            switch (accessorBlueprint.AccessorKind)
            {
                case PropertyAccessorKind.Get:
                    property.SetGetter(accessorBlueprint);
                    break;

                case PropertyAccessorKind.Set:
                case PropertyAccessorKind.Init:
                    property.SetSetter(accessorBlueprint);
                    break;
            }
        }

        MapperHelper.SetLocation(property, element);

        return property;
    }

    private static IEnumerable<AccessorElement> GetAccessors(
        ParsedElement element)
    {
        foreach (ParsedElement child in element.Children)
        {
            if (child is AccessorElement accessor)
            {
                yield return accessor;
            }
            else
            {
                foreach (AccessorElement descendant in GetAccessors(child))
                {
                    yield return descendant;
                }
            }
        }
    }
}