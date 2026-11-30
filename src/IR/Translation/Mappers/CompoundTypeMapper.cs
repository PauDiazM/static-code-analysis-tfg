using IR.Types;
using Parsers;
using Translation.Helpers;
namespace Translation.Mappers;

public class CompoundTypeMapper
{
    private readonly FieldMapper _fieldMapper;
    private readonly PropertyMapper _propertyMapper;

    private readonly Dictionary<ElementKind,
        Action<ParsedElement, CompoundTypeBlueprint>> _memberMappers;

    public CompoundTypeMapper(
        FieldMapper fieldMapper,
        PropertyMapper propertyMapper)
    {
        _fieldMapper = fieldMapper;
        _propertyMapper = propertyMapper;

        _memberMappers = new()
        {
            [ElementKind.Field] = MapFields,
            [ElementKind.Property] = MapProperty
        };
    }

    public CompoundTypeBlueprint Map(ParsedElement element)
    {
        if (element is not DeclarationElement declaration)
        {
            throw new ArgumentException(
                "Expected a DeclarationElement.",
                nameof(element));
        }

        CompoundTypeKind kind = element.Kind switch
        {
            ElementKind.Class => CompoundTypeKind.Class,
            ElementKind.Struct => CompoundTypeKind.Struct,
            ElementKind.Interface => CompoundTypeKind.Interface,
            ElementKind.Record => CompoundTypeKind.Record,
            ElementKind.Enum => CompoundTypeKind.Enum,

            _ => throw new ArgumentOutOfRangeException(
                nameof(element),
                element.Kind,
                "Unsupported compound type kind.")
        };

        var compoundType = new CompoundTypeBlueprint(
            declaration.Name,
            kind);

        foreach (ParsedElement child in element.Children)
        {
            if (_memberMappers.TryGetValue(child.Kind, out var mapper))
            {
                mapper(child, compoundType);
            }
            else if (child is DeclarationElement)
            {
                throw new NotSupportedException(
                    $"No member mapper registered for {child.Kind}.");
            }
        }

        MapperHelper.SetLocation(compoundType, element);

        return compoundType;
    }

    private void MapFields(
        ParsedElement element,
        CompoundTypeBlueprint container)
    {
        if (element is not DeclarationElement declaration)
        {
            throw new ArgumentException(
                "Expected a field DeclarationElement.",
                nameof(element));
        }

        foreach (var field in _fieldMapper.Map(declaration, container))
        {
            container.AddField(field);
        }
    }

    private void MapProperty(
        ParsedElement element,
        CompoundTypeBlueprint container)
    {
        if (element is not PropertyElement property)
        {
            throw new ArgumentException(
                "Expected a PropertyElement.",
                nameof(element));
        }

        container.AddProperty(
            _propertyMapper.Map(property, container));
    }
}