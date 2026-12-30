namespace CodeAnalysis.DependencyAnalysis.Graph;

public sealed record ProjectDependencyGraph
{
    public IReadOnlyList<FileDependencyGraph> FileGraphs { get; }
    public DependencyGraph Graph { get; }
    public IReadOnlyCollection<DependencyNode> Nodes => Graph.Nodes;
    public IReadOnlyCollection<DependencyEdge> Edges => Graph.Edges;

    public ProjectDependencyGraph(
        IEnumerable<FileDependencyGraph> fileGraphs,
        DependencyGraph graph)
    {
        ArgumentNullException.ThrowIfNull(fileGraphs);
        ArgumentNullException.ThrowIfNull(graph);

        FileGraphs = Array.AsReadOnly(fileGraphs.ToArray());
        Graph = graph;
    }
}
