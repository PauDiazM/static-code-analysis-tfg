using CodeAnalysis.DependencyAnalysis.Graph;

namespace CodeAnalysis.ImpactAnalysis;

public class ImpactAnalysisResult
{
    private const string Indent = "    ";
    private List<List<DependencyEdge>> _transitiveImpactPaths;

    public DependencyGraph ImpactGraph { get; }

    public DependencyNode TargetNode { get; }

    public IReadOnlyList<List<DependencyEdge>> TransitiveImpactPaths => _transitiveImpactPaths;

    public ImpactAnalysisResult(DependencyGraph impactGraph, DependencyNode rootNode)
    {
        ImpactGraph = impactGraph;
        TargetNode = rootNode;  
        _transitiveImpactPaths = new List<List<DependencyEdge>>();
    }
    
    public void PrintImpactAnalysisResult()
    {
        Console.WriteLine($"Impact Analysis Result for Target Node: {TargetNode.Blueprint.PrintLabel()}");
        
        PrintDirectImpact();

        PrintTransitiveImpact();
    }
    
    public void AddTransitiveImpactPath(List<DependencyEdge> path)
    {
        _transitiveImpactPaths.Add(path);
    }

    private void PrintImpactEdge(DependencyEdge edge, string indentation, bool includeLocation = true)
    {
        string text = $"{edge.From.Blueprint.PrintLabel()} " +
                    $"-{edge.Type}-> {edge.To.Blueprint.PrintLabel()} " +
                    $"[Scope: {edge.Scope}]";

        if (includeLocation)
        {
            var location = edge.From.Blueprint.Location;
            text += $" [Lines: {location.StartLine}-{location.EndLine}]" +
                    $" [Columns: {location.StartColumn}-{location.EndColumn}]";
        }

        Console.WriteLine($"{indentation}{text}");
    }
    private void PrintDirectImpact()
    {
        Console.WriteLine("Direct Impact Edges:");
        foreach (var edge in ImpactGraph.Edges.Where(edge => edge.To == TargetNode))
        {
            PrintImpactEdge(edge, Indent);
        }
    }

    private void PrintTransitiveImpact()
    {
        Console.WriteLine("Transitive Impact Paths:");
        foreach (var path in TransitiveImpactPaths)
        {
            Console.WriteLine($"{Indent}Impact Path:");
            foreach (var edge in path)
            {
                PrintImpactEdge(edge, Indent + Indent, false);
            }
        }
    }
}