namespace IR.Blueprints.Organization;

public class PartialNamespaceBlueprint : NamedBlueprint
{
    private readonly List<Blueprint> _declarations = [];

    public PartialNamespaceBlueprint(string name)
        : base(name)
    {
    }

    public UnifiedNamespaceBlueprint? UnifiedNamespace { get; set; }

    public IReadOnlyList<Blueprint> Declarations => _declarations.AsReadOnly();

    public override IEnumerable<Blueprint> GetChildren()
    {
        foreach (Blueprint declaration in _declarations)
        {
            yield return declaration;
        }
    }

    public void AddDeclaration(Blueprint declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);

        if (_declarations.Any(existing => existing.Id == declaration.Id))
        {
            throw new ArgumentException(
                "The same declaration cannot be added more than once.",
                nameof(declaration));
        }

        _declarations.Add(declaration);
    }

    public bool RemoveDeclaration(Blueprint declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        return _declarations.Remove(declaration);
    }

}