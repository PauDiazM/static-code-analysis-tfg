using IR.Blueprints;

namespace CodeAnalysis.DependencyAnalysis.Graph;

public class DependencyNode
{
    public Blueprint Blueprint { get; init; }

    public DependencyNode? Parent { get; init; }

    public DependencyNode(Blueprint blueprint, DependencyNode? parent)
    {
        Blueprint = blueprint;
        Parent = parent;
    }

}