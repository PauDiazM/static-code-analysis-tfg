using IR.Blueprints.Location;
using Source;

namespace IR.Blueprints.Organization;

public class NamespaceBlueprint : NamedBlueprint
{
    private readonly List<Blueprint> _declarations = [];
    private readonly Dictionary<Blueprint, FileBlueprint> _declarationFiles =
        new(ReferenceEqualityComparer.Instance);
    
    private readonly List<SourceBlueprintLocation> _sourceLocations = [];

    public NamespaceBlueprint(string name)
        : base(name)
    {
    }

    public IReadOnlyList<Blueprint> Declarations => _declarations.AsReadOnly();

    public IReadOnlyList<SourceBlueprintLocation> SourceLocations
    => _sourceLocations;

    public override IEnumerable<Blueprint> GetChildren()
    {
        foreach (Blueprint declaration in _declarations)
        {
            yield return declaration;
        }
    }

    public SourceBlueprintLocation? GetLocation(FileBlueprint file)
    {
        ArgumentNullException.ThrowIfNull(file);

        SourceBlueprintLocation? firstLocation = null;
        SourceBlueprintLocation? lastLocation = null;

        foreach (SourceBlueprintLocation sourceLocation in GetSourceLocations(file))
        {
            if (firstLocation is null ||
                sourceLocation.Span.StartOffset < firstLocation.Span.StartOffset)
            {
                firstLocation = sourceLocation;
            }

            if (lastLocation is null ||
                sourceLocation.Span.EndOffset > lastLocation.Span.EndOffset)
            {
                lastLocation = sourceLocation;
            }
        }

        if (firstLocation is null || lastLocation is null)
        {
            return null;
        }

        return new SourceBlueprintLocation(
            file,
            new SourceSpan(
                firstLocation.Span.StartOffset,
                lastLocation.Span.EndOffset - firstLocation.Span.StartOffset),
            firstLocation.StartLine,
            firstLocation.StartColumn,
            lastLocation.EndLine,
            lastLocation.EndColumn);
    }

    public void AddDeclaration(Blueprint declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);

        if (_declarations.Any(existing => existing.Id == declaration.Id))
        {
            throw new ArgumentException("The same declaration cannot be added more than once.", nameof(declaration));
        }

        _declarations.Add(declaration);
    }

    public void SetDeclarationFile(Blueprint declaration, FileBlueprint file)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        ArgumentNullException.ThrowIfNull(file);

        _declarationFiles[declaration] = file;
    }

    public bool DeclarationBelongsToFile(
        Blueprint declaration,
        FileBlueprint file)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        ArgumentNullException.ThrowIfNull(file);

        return TryGetDeclarationFile(declaration, out FileBlueprint? owner) &&
               ReferenceEquals(owner, file);
    }

    public bool TryGetDeclarationFile(
        Blueprint declaration,
        out FileBlueprint? file)
    {
        ArgumentNullException.ThrowIfNull(declaration);

        return _declarationFiles.TryGetValue(declaration, out file);
    }

    public void AddSourceLocation(SourceBlueprintLocation location)
    {
        ArgumentNullException.ThrowIfNull(location);

        _sourceLocations.Add(location);
    }

    private IEnumerable<SourceBlueprintLocation> GetSourceLocations(FileBlueprint file)
    {
        foreach (SourceBlueprintLocation sourceLocation in _sourceLocations)
        {
            if (ReferenceEquals(sourceLocation.File, file))
            {
                yield return sourceLocation;
            }
        }

        foreach (NamespaceBlueprint childNamespace in _declarations.OfType<NamespaceBlueprint>())
        {
            foreach (SourceBlueprintLocation sourceLocation in childNamespace.GetSourceLocations(file))
            {
                yield return sourceLocation;
            }
        }
    }
}