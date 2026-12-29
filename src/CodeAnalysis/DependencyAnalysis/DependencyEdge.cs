namespace CodeAnalysis.DependencyAnalysis.Graph;

[Flags]
public enum DependencyEdgeType
{
    Uses = 1 << 0,
    Implements = 1 << 1,
    Inherits = 1 << 2,
    Calls = 1 << 3,
    References = 1 << 4
}

public enum DependencyEdgeScope
{
    Internal,
    External
}

public record DependencyEdge
{
    public DependencyNode From { get; init; }
    public DependencyNode To { get; init; }
    public DependencyEdgeType Type { get; init; }
    public DependencyEdgeScope Scope { get; init; }

    public DependencyEdge(DependencyNode from, DependencyNode to, 
        DependencyEdgeType type, DependencyEdgeScope scope)
    {
        From = from;
        To = to;
        Type = type;
        Scope = scope;
    }
}