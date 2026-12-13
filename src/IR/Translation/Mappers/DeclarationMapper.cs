using IR.Blueprints;
using IR.Blueprints.Organization;
using Parsers;

namespace Translation.Mappers;

public class DeclarationMapper
{
    private readonly NamespaceMapper _namespaceMapper;
    private readonly CompoundTypeMapper _compoundTypeMapper;
    private readonly Action<ParsedElement, string>? _reportUnsupported;

    private readonly Dictionary<ElementKind, Func<ParsedElement, Blueprint>> _mappers;

    public DeclarationMapper(
        NamespaceMapper namespaceMapper,
        CompoundTypeMapper compoundTypeMapper,
        Action<ParsedElement, string>? reportUnsupported = null)
    {
        _namespaceMapper = namespaceMapper;
        _compoundTypeMapper = compoundTypeMapper;
        _reportUnsupported = reportUnsupported;

        _mappers = new()
        {
            [ElementKind.Class] = _compoundTypeMapper.Map,
            [ElementKind.Struct] = _compoundTypeMapper.Map,
            [ElementKind.Interface] = _compoundTypeMapper.Map,
            [ElementKind.Record] = _compoundTypeMapper.Map,
            [ElementKind.Enum] = _compoundTypeMapper.Map
        };
    }

    public Blueprint? Map(
        ParsedElement element,
        FileBlueprint? file = null)
    {
        ArgumentNullException.ThrowIfNull(element);

        try
        {
            if (element.Kind == ElementKind.Namespace)
            {
                return MapNamespace(element, file);
            }

            if (!_mappers.TryGetValue(element.Kind, out var mapper))
            {
                return null;
            }

            return mapper(element);
        }
        catch (Exception exception) when (exception is not ParsedElementTranslationException)
        {
            throw ParsedElementTranslationException.For(element, exception);
        }
    }

    private PartialNamespaceBlueprint MapNamespace(
        ParsedElement element,
        FileBlueprint? file)
    {
        PartialNamespaceBlueprint namespaceBlueprint = _namespaceMapper.Map(element);

        foreach (ParsedElement child in element.Children)
        {
            if (child.Kind is ElementKind.Identifier or ElementKind.QualifiedName)
                continue;

            Blueprint? declaration = Map(child, file);

            if (declaration is not null)
            {
                namespaceBlueprint.AddDeclaration(declaration);
            }
            else if (_reportUnsupported is not null)
            {
                _reportUnsupported(child, $"No declaration mapper is available for {child.Kind}.");
            }
            else if (file is not null)
            {
                throw new NotSupportedException($"No declaration mapper is available for {child.Kind}.");
            }
        }

        return namespaceBlueprint;
    }
}
