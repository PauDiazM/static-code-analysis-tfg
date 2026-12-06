using IR.Blueprints;
using IR;
using IR.Blueprints.Organization;
using Parsers;

namespace Translation.Mappers;

public class DeclarationMapper
{
    private readonly NamespaceMapper _namespaceMapper;
    private readonly CompoundTypeMapper _compoundTypeMapper;

    private readonly Dictionary<ElementKind, Func<ParsedElement, Blueprint>> _mappers;

    public DeclarationMapper(
        NamespaceMapper namespaceMapper,
        CompoundTypeMapper compoundTypeMapper)
    {
        _namespaceMapper = namespaceMapper;
        _compoundTypeMapper = compoundTypeMapper;

        _mappers = new()
        {
            [ElementKind.Namespace] = MapNamespace,

            [ElementKind.Class] = _compoundTypeMapper.Map,
            [ElementKind.Struct] = _compoundTypeMapper.Map,
            [ElementKind.Interface] = _compoundTypeMapper.Map,
            [ElementKind.Record] = _compoundTypeMapper.Map,
            [ElementKind.Enum] = _compoundTypeMapper.Map
        };
    }

    public Blueprint Map(ParsedElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (!_mappers.TryGetValue(element.Kind, out var mapper))
        {
            throw new NotSupportedException(
                $"No mapper registered for declaration kind {element.Kind}.");
        }

        return mapper(element);
    }

    private NamespaceBlueprint MapNamespace(ParsedElement element)
    {
        NamespaceBlueprint namespaceBlueprint = _namespaceMapper.Map(element);

        foreach (ParsedElement child in element.Children)
        {
            if (child.Kind == ElementKind.Identifier)
                continue;

            namespaceBlueprint.AddDeclaration(Map(child));
        }

        return namespaceBlueprint;
    }
}
