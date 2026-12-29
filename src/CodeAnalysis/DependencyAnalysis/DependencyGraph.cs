namespace CodeAnalysis.DependencyAnalysis.Graph;

public class DependencyGraph
{
    public HashSet<DependencyNode> _nodes { get; } = new HashSet<DependencyNode>();

    public HashSet<DependencyEdge> _edges { get; } = new HashSet<DependencyEdge>();

    public IReadOnlyCollection<DependencyNode> Nodes => _nodes;
    public IReadOnlyCollection<DependencyEdge> Edges => _edges;

    public bool AddNode(DependencyNode node)
    {
        return _nodes.Add(node);
    }

    public bool AddEdge(DependencyEdge edge)
    {
        return _edges.Add(edge);
    }
}
