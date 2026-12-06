using IR.Blueprints.Organization;
using Parsers;
using Translation.Helpers;
namespace Translation.Mappers;

public class NamespaceMapper
{
    public NamespaceBlueprint Map(ParsedElement element)
    {
        if (element is not DeclarationElement declaration ||
            element.Kind != ElementKind.Namespace)
        {
            throw new ArgumentException(
                "Expected a namespace DeclarationElement.",
                nameof(element));
        }

        NamespaceBlueprint @namespace = new NamespaceBlueprint(declaration.Name);
        MapperHelper.SetLocation(@namespace, element);

        return @namespace;
    }
}
