using IR.Blueprints.References;
using IR.Blueprints.Types;
using Parsers;
using Translation.Helpers;
namespace Translation.Mappers;

public class CompoundTypeMapper
{
    private readonly FieldMapper _fieldMapper;
    private readonly EnumMemberMapper _enumMemberMapper;
    private readonly PropertyMapper _propertyMapper;
    private readonly CallableMapper _callableMapper;
    private readonly TypeReferenceMapper _typeReferenceMapper;
    private readonly Action<ParsedElement, string>? _reportUnsupported;

    private readonly Dictionary<ElementKind,
        Action<ParsedElement, CompoundTypeBlueprint>> _memberMappers;

    public CompoundTypeMapper(
        FieldMapper fieldMapper,
        EnumMemberMapper enumMemberMapper,
        PropertyMapper propertyMapper,
        CallableMapper callableMapper,
        TypeReferenceMapper typeReferenceMapper,
        Action<ParsedElement, string>? reportUnsupported = null)
    {
        _fieldMapper = fieldMapper;
        _enumMemberMapper = enumMemberMapper;
        _propertyMapper = propertyMapper;
        _callableMapper = callableMapper;
        _typeReferenceMapper = typeReferenceMapper;
        _reportUnsupported = reportUnsupported;

        _memberMappers = new()
        {
            [ElementKind.Field] = MapFields,
            [ElementKind.EnumMember] = MapEnumMember,
            [ElementKind.Property] = MapProperty,
            [ElementKind.Method] = MapCallable,
            [ElementKind.Callable] = MapCallable,
            [ElementKind.Constructor] = MapCallable,
            [ElementKind.Destructor] = MapCallable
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
        compoundType.Characteristics = MapCharacteristics(declaration.Modifiers);

        foreach (ParsedElement child in element.Children)
        {
            if (child.Kind == ElementKind.InheritanceList)
            {
                MapInheritance(child, compoundType);
            }
            else if (_memberMappers.TryGetValue(child.Kind, out var mapper))
            {
                try
                {
                    mapper(child, compoundType);
                }
                catch (NotSupportedException exception) when (_reportUnsupported is not null)
                {
                    _reportUnsupported(child, exception.Message);
                }
            }
            else if (child is DeclarationElement or UnknownElement { IsMember: true }
                || child.Kind is ElementKind.Indexer or ElementKind.Event or ElementKind.Delegate)
            {
                string reason = $"No member mapper registered for {child.Kind}.";
                if (_reportUnsupported is null)
                    throw new NotSupportedException(reason);
                _reportUnsupported(child, reason);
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

    private void MapEnumMember(
        ParsedElement element,
        CompoundTypeBlueprint container) =>
        container.AddField(_enumMemberMapper.Map(element, container));

    private void MapCallable(
        ParsedElement element,
        CompoundTypeBlueprint container) =>
        _callableMapper.Map(element, container);

    private void MapInheritance(
        ParsedElement element,
        CompoundTypeBlueprint container)
    {
        ParsedElement[] inheritedTypes = element.Children
            .Where(child => child.Kind == ElementKind.InheritedType)
            .ToArray();

        for (int index = 0; index < inheritedTypes.Length; index++)
        {
            TypeReference type = _typeReferenceMapper.Map(inheritedTypes[index]);
            bool isClassBase = index == 0
                && container.Kind is CompoundTypeKind.Class or CompoundTypeKind.Record;

            if (isClassBase)
            {
                container.AddBaseType(type);
            }
            else
            {
                container.AddImplementedInterface(type);
            }
        }
    }

    private static CompoundTypeCharacteristics MapCharacteristics(
        IEnumerable<string> modifiers)
    {
        CompoundTypeCharacteristics result = CompoundTypeCharacteristics.None;
        foreach (string modifier in modifiers)
        {
            result |= modifier switch
            {
                "abstract" => CompoundTypeCharacteristics.Abstract,
                "sealed" => CompoundTypeCharacteristics.Sealed,
                "static" => CompoundTypeCharacteristics.Static,
                "partial" => CompoundTypeCharacteristics.Partial,
                "file" => CompoundTypeCharacteristics.File,
                "private" => CompoundTypeCharacteristics.Private,
                "protected" => CompoundTypeCharacteristics.Protected,
                _ => CompoundTypeCharacteristics.None
            };
        }

        return result;
    }
}