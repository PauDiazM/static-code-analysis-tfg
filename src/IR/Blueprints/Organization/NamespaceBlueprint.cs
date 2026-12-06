using IR.Blueprints.Location;

namespace IR.Blueprints.Organization;

public class NamespaceBlueprint : NamedBlueprint
{
    private readonly List<Blueprint> _declarations = [];
    
    private readonly List<SourceBlueprintLocation> _sourceLocations = [];

    public NamespaceBlueprint(string name)
        : base(name)
    {
    }

    public IReadOnlyList<Blueprint> Declarations => _declarations.AsReadOnly();

    public IReadOnlyList<SourceBlueprintLocation> SourceLocations
    => _sourceLocations;

    public void AddDeclaration(Blueprint declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);

        if (_declarations.Any(existing => existing.Id == declaration.Id))
        {
            throw new ArgumentException("The same declaration cannot be added more than once.", nameof(declaration));
        }

        _declarations.Add(declaration);
    }

    public void AddSourceLocation(SourceBlueprintLocation location)
    {
        ArgumentNullException.ThrowIfNull(location);

        _sourceLocations.Add(location);
    }
}