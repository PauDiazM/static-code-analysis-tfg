using CodeAnalysis.DependencyAnalysis.Graph;
using IR.Blueprints;

namespace CodeAnalysis.DependencyAnalysis.ImpactAnalysis;

public sealed class DirectImpactAnalysisResult
{
    public DependencyNode TargetNode { get; }

    private readonly List<DependencyRelation> _dependencyRelations = new();

    public IReadOnlyList<DependencyRelation> DependencyRelations => _dependencyRelations;

    public DirectImpactAnalysisResult(DependencyNode targetNode)
    {
        ArgumentNullException.ThrowIfNull(targetNode);
        TargetNode = targetNode;
    }

    public void AddDependencyRelation(DependencyNode impactedNode, DependencyEdge edge, ImpactType impactType)
    {
        ArgumentNullException.ThrowIfNull(impactedNode);
        ArgumentNullException.ThrowIfNull(edge);
        _dependencyRelations.Add(new DependencyRelation(impactedNode, 
        edge, 
        impactType));
    }

    public void PrintDirectImpactAnalysisResult()
    {
        foreach (var relation in _dependencyRelations)
        {
            if(relation.Edge.From.Blueprint is NamedBlueprint namedFrom
                && relation.Edge.To.Blueprint is NamedBlueprint namedTo)
            {
                Console.WriteLine($"{namedFrom.GetType().Name}.{namedFrom.Name} " + 
                        $"-{relation.Edge.Type}-> " +
                        $"{namedTo.GetType().Name}.{namedTo.Name} " +
                        $"Scope: {relation.Edge.Scope} " +
                        $"Lines: {namedFrom.Location.StartLine}-{namedFrom.Location.EndLine}, " +
                        $"Columns: {namedFrom.Location.StartColumn}-{namedFrom.Location.EndColumn}, ");
            }
            else
            {
                Console.WriteLine($"{relation.Edge.From.Blueprint.GetType().Name} " +
                $"-{relation.Edge.Type}-> " +
                $"{relation.Edge.To.Blueprint.GetType().Name} ({relation.ImpactType})");
            }
        }
    }
}