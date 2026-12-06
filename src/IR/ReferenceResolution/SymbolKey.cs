using Factories.Languages;
using IR.Blueprints.Organization;

namespace IR.ReferenceResolution;

public record SymbolKey
{
    public SymbolKey(string name, Language language, NamespaceBlueprint? @namespace = null)
    {
        Name = name;
        Language = language;
        Namespace = @namespace;
    }

    public string Name { get; init; } = String.Empty;
    public Language Language { get; init; }
    public NamespaceBlueprint? Namespace { get; init; }
}