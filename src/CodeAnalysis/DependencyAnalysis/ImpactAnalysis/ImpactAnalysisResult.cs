using CodeAnalysis.DependencyAnalysis.Graph;

namespace CodeAnalysis.ImpactAnalysis;

public class ImpactAnalysisResult
{
    public DependencyGraph ImpactGraph { get; }

    public DependencyNode TargetNode { get; }

    public ImpactAnalysisResult(DependencyGraph impactGraph, DependencyNode rootNode)
    {
        ImpactGraph = impactGraph;
        TargetNode = rootNode;  
    }
    
    public void PrintImpactAnalysisResult()
    {
        Console.WriteLine($"Impact Analysis Result for Target Node: {TargetNode}");
        
        PrintDirectImpact();
    }

    private void PrintDirectImpact()
    {
        Console.WriteLine("Direct Impact Edges:");
        foreach (var edge in ImpactGraph.Edges.Where(edge => edge.To == TargetNode))
        {
            Console.WriteLine($"{edge.From.Blueprint.PrintLabel()} " + 
                $"-{edge.Type}-> " +
                $"{edge.To.Blueprint.PrintLabel()} " +
                $"[Scope: {edge.Scope}] " +
                $"[StartLine: {edge.From.Blueprint.Location.StartLine}, EndLine: {edge.From.Blueprint.Location.EndLine}] " +
                $"[StartColumn: {edge.From.Blueprint.Location.StartColumn}, EndColumn: {edge.From.Blueprint.Location.EndColumn}]");
        }
    }
}