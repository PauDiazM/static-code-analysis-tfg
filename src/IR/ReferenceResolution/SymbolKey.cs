using Factories.Languages;

namespace IR.ReferenceResolution;

public record SymbolKey
{
    public SymbolKey(string name, Language language, string? @namespace = null)
    {
        Name = name;
        Language = language;
        Namespace = @namespace;
    }

    public string Name { get; init; } = String.Empty;
    public Language Language { get; init; }
    public string? Namespace { get; init; }
}