namespace IR.Blueprints.Organization;

public class UnifiedNamespaceBlueprint : NamedBlueprint
{
    private readonly List<PartialNamespaceBlueprint> _partialNamespaces = [];

    public UnifiedNamespaceBlueprint(string name)
        : base(name)
    {
    }

    public IReadOnlyList<PartialNamespaceBlueprint> PartialNamespaces => 
        _partialNamespaces.AsReadOnly();

    public override IEnumerable<Blueprint> GetChildren()
    {
        foreach (PartialNamespaceBlueprint partial in _partialNamespaces)
        {
            yield return partial;
        }
    }

    public void AddPartialNamespace(PartialNamespaceBlueprint namespaceBlueprint)
    {
        ArgumentNullException.ThrowIfNull(namespaceBlueprint);

        if (_partialNamespaces.Any(partial =>
            ReferenceEquals(partial, namespaceBlueprint)))
        {
            return;
        }

        _partialNamespaces.Add(namespaceBlueprint);
        namespaceBlueprint.UnifiedNamespace = this;
    }

}