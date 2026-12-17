using IR.Blueprints;

namespace CodeAnalysis.DependencyAnalysis.Graph;

public class CompositeDependencyNode : DependencyNode
{
    public DependencyGraph ChildGraph { get; } = new DependencyGraph();
    public CompositeDependencyNode(Blueprint blueprint, DependencyNode? parent) : base(blueprint, parent)
    {
    }
}