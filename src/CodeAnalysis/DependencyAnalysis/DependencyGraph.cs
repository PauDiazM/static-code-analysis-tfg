namespace CodeAnalysis.DependencyAnalysis.Graph;

public class DependencyGraph
{
    public HashSet<DependencyNode> Nodes { get; } = new HashSet<DependencyNode>();

    public List<DependencyEdge> Edges { get; } = new List<DependencyEdge>();

    public void AddNode(DependencyNode node)
    {
        Nodes.Add(node);
    }

    public void AddEdge(DependencyEdge edge)
    {
        Edges.Add(edge);
    }

}
