using CodeAnalysis.DependencyAnalysis.Graph;

namespace CodeAnalysis.DependencyAnalysis.ImpactAnalysis;

public record DependencyRelation
{
    public DependencyNode ImpactedNode { get; init; }

    public DependencyEdge Edge { get; init; }

    public ImpactType ImpactType { get; init; }

    public int Depth { get; private set; } = 0;

    private void CalculateDepth()
    {
        DependencyNode currentNode = ImpactedNode;

        while(currentNode.Parent != null)
        {
            Depth++;
            currentNode = currentNode.Parent;
        }
    }

    public DependencyRelation(DependencyNode impactedNode, DependencyEdge edge, ImpactType impactType)
    {
        ArgumentNullException.ThrowIfNull(impactedNode);
        ArgumentNullException.ThrowIfNull(edge);
        ImpactedNode = impactedNode;
        Edge = edge;
        ImpactType = impactType;
        CalculateDepth();
    }
}

public enum ImpactType
{
    Direct,
    Transitive
}