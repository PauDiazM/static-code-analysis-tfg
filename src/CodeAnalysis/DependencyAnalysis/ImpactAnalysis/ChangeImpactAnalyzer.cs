using CodeAnalysis.DependencyAnalysis.Graph;
using IR.Blueprints;

namespace CodeAnalysis.DependencyAnalysis.ImpactAnalysis;

public class ChangeImpactAnalyzer
{
    private Dictionary<Type, List<DependencyNode>> _dependencyNodesByType = new();

    private Dictionary<DependencyNode, ImpactAnalysisResult> _directImpactAnalysisResults = new();

    private void Initialize()
    {
        foreach (DependencyNode node in ProjectGraph.Nodes)
        {
            RecursivelyGetDeclarations(node);
        }
    }

    private void RecursivelyGetDeclarations(DependencyNode node)
    {
        Type nodeType = node.Blueprint.GetType();
        if (!_dependencyNodesByType.ContainsKey(nodeType))
        {
            _dependencyNodesByType[nodeType] = new List<DependencyNode>();
        }
        _dependencyNodesByType[nodeType].Add(node);

        if (node is CompositeDependencyNode compositeNode)
        {
            foreach (DependencyNode child in compositeNode.ChildGraph.Nodes)
            {
                RecursivelyGetDeclarations(child);
            }
        }
    }

    public DependencyGraph ProjectGraph { get; }

    public ChangeImpactAnalyzer(DependencyGraph projectGraph)
    {
        ProjectGraph = projectGraph;
        Initialize();
    }
    
    private CompositeDependencyNode GetContainingFile(DependencyNode node)
    {
        while(node.Parent != null)
        {
            if(node.Parent is CompositeDependencyNode compositeNode)
            {
                return compositeNode;
            }
            node = node.Parent;
        }
        throw new InvalidOperationException("Containing file not found.");
    }

    public void ImpactAnalysis()
    {
        while (true)
        {
            Console.WriteLine("Choose a type to analyze: ");
            int number = 0;
            foreach (var type in _dependencyNodesByType.Keys)
            {
                Console.WriteLine($"{number}: {type.Name}");
                number++;
            }
            int chosenNumber = int.Parse(Console.ReadLine() ?? "-1");
            Type chosenType = _dependencyNodesByType.Keys.ElementAt(chosenNumber);
            
            Console.WriteLine("Choose a node to analyze: ");
            int nodeNumber = 0;
            foreach(var node in _dependencyNodesByType[chosenType])
            {
                if (node.Blueprint is not NamedBlueprint namedBlueprint)
                    continue;
                Console.WriteLine($"{nodeNumber}: Node: {namedBlueprint.Name}");
                nodeNumber++;
            }
            int chosenNodeNumber = int.Parse(Console.ReadLine() ?? "-1");
            DependencyNode chosenNode = _dependencyNodesByType[chosenType][chosenNodeNumber];

            Console.WriteLine("Choose an impact type to analyze: ");
            Console.WriteLine("1: Direct Impact");
            Console.WriteLine("2: Transitive Impact");
            Console.WriteLine("3: All Impacts");
            int impactType = int.Parse(Console.ReadLine() ?? "-1");
            switch (impactType)
            {
                case 1:
                    AnalyzeDirectImpact(chosenNode);
                    break;
                case 2:
                    AnalyzeTransitiveImpact(chosenNode);
                    break;
                case 3:
                    AnalyzeAllImpacts(chosenNode);
                    break;
                default:
                    Console.WriteLine("Invalid impact type chosen.");
                    break;
            }

        }
    }
    private void AnalyzeDirectImpact(DependencyNode node)
    {
        // Analyze local (same file) dependencies impacting the given node
        CompositeDependencyNode file = GetContainingFile(node);
        foreach(var edge in file.ChildGraph.Edges)
        {
            if(ReferenceEquals(edge.To, node))
            {
                if(!_directImpactAnalysisResults.ContainsKey(node))
                {
                    _directImpactAnalysisResults[node] = new ImpactAnalysisResult(node);
                }
                _directImpactAnalysisResults[node].AddDependencyRelation(edge.From, edge, ImpactType.Direct);
            }
        }

        // Analyze external (out of file) dependencies impacting the given node
        foreach (var edge in ProjectGraph.Edges)
        {
            if(ReferenceEquals(edge.To, node))
            {
                if(!_directImpactAnalysisResults.ContainsKey(node))
                {
                    _directImpactAnalysisResults[node] = new ImpactAnalysisResult(node);
                }
                _directImpactAnalysisResults[node].AddDependencyRelation(edge.From, edge, ImpactType.Direct);
            }
        }

        Console.WriteLine("Direct impact analysis results: ");
        if (_directImpactAnalysisResults.ContainsKey(node))
        {
            var result = _directImpactAnalysisResults[node];
            foreach (var relation in result.DependencyRelations)
            {
                if(relation.Edge.From.Blueprint is NamedBlueprint namedFrom
                    && relation.Edge.To.Blueprint is NamedBlueprint namedTo)
                {
                    Console.WriteLine($"{namedFrom.Name} -> {namedTo.Name} ({relation.ImpactType})");
                }
            }
        }
    }

    private void AnalyzeTransitiveImpact(DependencyNode node)
    {
        Console.WriteLine("To be implemented");
    }
    
    private void AnalyzeAllImpacts(DependencyNode node)
    {
        AnalyzeDirectImpact(node);
        AnalyzeTransitiveImpact(node);
    }
}
