using IR.Blueprints.References;
using Parsers;

namespace Translation.Mappers;

public class TypeReferenceMapper
{
    private readonly Action<ParsedElement, string>? _reportUnsupported;

    public TypeReferenceMapper(Action<ParsedElement, string>? reportUnsupported = null)
    {
        _reportUnsupported = reportUnsupported;
    }

    public TypeReference Map(
        ParsedElement typeElement,
        bool isNullable = false)
    {
        ArgumentNullException.ThrowIfNull(typeElement);

        TypeReference typeReference = typeElement switch
        {
            GenericNameElement genericName => MapGenericType(genericName),
            _ when typeElement.Kind == ElementKind.ArrayType
                => MapArrayType(typeElement),
            _ when typeElement.Kind == ElementKind.NullableType
                => MapNullableType(typeElement),
            _ when typeElement.Kind == ElementKind.InheritedType
                => Map(FindTypeElement(typeElement)),
            _ when typeElement.Kind == ElementKind.QualifiedName
                => MapQualifiedName(typeElement),
            _ when typeElement.Kind is ElementKind.PredefinedType
                or ElementKind.Identifier
                => MapNamedType(typeElement),
            UnknownElement { IsType: true } unknown => MapUnsupportedType(unknown),
            _ => throw new ArgumentException(
                "Element must represent a parsed type.",
                nameof(typeElement))
        };

        typeReference.IsNullable |= isNullable;
        return typeReference;
    }

    public static ParsedElement FindTypeElement(ParsedElement parent)
    {
        ArgumentNullException.ThrowIfNull(parent);

        return parent.Children.FirstOrDefault(
            IsType)
            ?? throw new ArgumentException(
                $"Element {parent.Kind} does not contain a parsed type.",
                nameof(parent));
    }

    public static bool IsTypeElement(ElementKind kind) =>
        kind is ElementKind.PredefinedType
            or ElementKind.Identifier
            or ElementKind.GenericName
            or ElementKind.QualifiedName
            or ElementKind.ArrayType
            or ElementKind.NullableType;

    public static bool IsType(ParsedElement element) =>
        IsTypeElement(element.Kind) || element is UnknownElement { IsType: true };

    private TypeReference MapUnsupportedType(UnknownElement element)
    {
        string reason = $"No type mapper is available for {element.NodeKind}.";
        if (_reportUnsupported is null)
            throw new NotSupportedException(reason);

        _reportUnsupported(element, reason);
        return new UnsupportedTypeReference(element.Text, reason);
    }

    private TypeReference MapGenericType(GenericNameElement element)
    {
        var genericType = new GenericTypeReference(
            new NamedTypeReference(element.BaseType));

        foreach (ParsedElement argument in element.ArgumentTypes)
        {
            genericType.TypeArguments.Add(Map(argument));
        }

        return genericType;
    }

    private TypeReference MapArrayType(ParsedElement element)
    {
        TypeReference arrayElementType = Map(FindTypeElement(element));
        IEnumerable<ParsedElement> dimensions = element.Children
            .Where(child => child.Kind == ElementKind.ArrayDimensionList);

        foreach (ParsedElement dimensionList in dimensions)
        {
            arrayElementType = new ArrayTypeReference(
                arrayElementType,
                dimensionList.Children.Count);
        }

        return arrayElementType;
    }

    private TypeReference MapNullableType(ParsedElement element)
    {
        TypeReference type = Map(FindTypeElement(element));
        type.IsNullable = true;
        return type;
    }

    private TypeReference MapQualifiedName(ParsedElement element)
    {
        ParsedElement? genericName = element.Children.LastOrDefault(
            child => child is GenericNameElement);

        if (genericName is not GenericNameElement generic)
        {
            return MapNamedType(element);
        }

        ParsedElement? qualifier = element.Children.FirstOrDefault(
            child => !ReferenceEquals(child, genericName));
        string baseType = string.IsNullOrWhiteSpace(qualifier?.Text)
            ? generic.BaseType
            : $"{qualifier.Text}.{generic.BaseType}";

        var genericType = new GenericTypeReference(
            new NamedTypeReference(baseType));
        foreach (ParsedElement argument in generic.ArgumentTypes)
        {
            genericType.TypeArguments.Add(Map(argument));
        }

        return genericType;
    }

    private static NamedTypeReference MapNamedType(ParsedElement element)
    {
        string name = element is IdentifierElement identifier
            ? identifier.Name
            : element.Text;

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException(
                "A parsed named type must have a name.",
                nameof(element));
        }

        return new NamedTypeReference(name);
    }
}
