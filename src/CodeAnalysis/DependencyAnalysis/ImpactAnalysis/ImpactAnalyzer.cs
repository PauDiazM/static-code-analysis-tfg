using CodeAnalysis.DependencyAnalysis.Graph;
using IR.Blueprints;
using IR.Blueprints.Organization;

namespace CodeAnalysis.ImpactAnalysis;

public sealed class ImpactAnalyzer
{
    private DependencyGraph _projectGraph { get; }

    public ImpactAnalyzer(DependencyGraph projectGraph)
    {
        _projectGraph = projectGraph;
    }

    public ImpactAnalysisResult AnalyzeImpact()
    {
        return AnalyzeImpact(Console.In, Console.Out);
    }

    public ImpactAnalysisResult AnalyzeImpact(TextReader input, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);

        Dictionary<Type, List<DependencyNode>> nodesByType = new();
        Stack<DependencyNode> pending = new(_projectGraph.Nodes);

        while (pending.TryPop(out DependencyNode? node))
        {
            Type type = node.Blueprint.GetType();
            if (!nodesByType.TryGetValue(type, out List<DependencyNode>? nodes))
            {
                nodes = new List<DependencyNode>();
                nodesByType.Add(type, nodes);
            }
            nodes.Add(node);

            if (node is CompositeDependencyNode compositeNode)
            {
                foreach (DependencyNode child in compositeNode.ChildGraph.Nodes)
                    pending.Push(child);
            }
        }

        if (nodesByType.Count == 0)
            throw new InvalidOperationException("There are no nodes to analyze.");

        List<Type> types = nodesByType.Keys.OrderBy(type => type.FullName, StringComparer.Ordinal).ToList();
        output.WriteLine("Choose a type to analyze:");
        for (int i = 0; i < types.Count; i++)
            output.WriteLine($"{i}: {types[i].Name}");

        Type selectedType = types[ReadSelection(input, output, types.Count)];
        List<DependencyNode> candidates = nodesByType[selectedType]
            .OrderBy(GetNodeLabel, StringComparer.Ordinal)
            .ToList();
        output.WriteLine("Choose a node to analyze:");
        for (int i = 0; i < candidates.Count; i++)
            output.WriteLine($"{i}: {GetNodeLabel(candidates[i])}");

        return AnalyzeImpact(candidates[ReadSelection(input, output, candidates.Count)]);
    }

    private static int ReadSelection(TextReader input, TextWriter output, int count)
    {
        while (true)
        {
            string selection = input.ReadLine()
                ?? throw new EndOfStreamException("Input ended while waiting for a selection.");
            if (int.TryParse(selection, out int index) && index >= 0 && index < count)
                return index;

            output.WriteLine($"Invalid selection. Enter a number between 0 and {count - 1}.");
        }
    }

    private static string GetNodeLabel(DependencyNode node)
    {
        List<string> parts = new();
        for (DependencyNode? current = node; current is not null; current = current.Parent)
        {
            parts.Add(current.Blueprint switch
            {
                NamedBlueprint named => named.Name,
                _ => current.Blueprint.GetType().Name
            });
        }
        parts.Reverse();

        string label = string.Join(" > ", parts);
        int line = node.Blueprint.Location.StartLine;
        return line > 0 ? $"{label} (line {line})" : label;
    }

    public ImpactAnalysisResult AnalyzeImpact(DependencyNode node)
    {
        DependencyGraph impactGraph = new();
        Queue<DependencyNode> pending = new();

        impactGraph.AddNode(node);
        pending.Enqueue(node);

        while (pending.Count > 0)
        {
            DependencyNode current = pending.Dequeue();

            foreach (DependencyEdge edge in GetAllDirectEdges(current))
            {
                impactGraph.AddEdge(edge);

                if (impactGraph.AddNode(edge.From))
                    pending.Enqueue(edge.From);
            }
        }

        ImpactAnalysisResult result = new ImpactAnalysisResult(impactGraph, node);

        CalculateTransitiveImpactPaths(result);

        return result;
    }

    private void CalculateTransitiveImpactPaths(ImpactAnalysisResult result)
    {
        HashSet<DependencyNode> visited = new() { result.TargetNode };
        foreach (var edge in result.ImpactGraph.Edges.Where(edge => edge.To == result.TargetNode))
        {
            if (!visited.Add(edge.From))
                continue;

            List<DependencyEdge> path = new() { edge };
            CalculateTransitiveImpactPathsRecursive(result, path, edge.From, visited);
            visited.Remove(edge.From);
        }
    }

    private void CalculateTransitiveImpactPathsRecursive(
        ImpactAnalysisResult result,
        List<DependencyEdge> currentPath,
        DependencyNode currentNode,
        HashSet<DependencyNode> visited)
    {
        bool extended = false;
        foreach (var edge in result.ImpactGraph.Edges.Where(edge => edge.To == currentNode))
        {
            if (!visited.Add(edge.From))
                continue;

            extended = true;
            currentPath.Add(edge);
            CalculateTransitiveImpactPathsRecursive(result, currentPath, edge.From, visited);
            currentPath.RemoveAt(currentPath.Count - 1);
            visited.Remove(edge.From);
        }

        if (!extended && currentPath.Count > 1)
            result.AddTransitiveImpactPath(new List<DependencyEdge>(currentPath));
    }

    private List<DependencyEdge> GetAllDirectEdges(DependencyNode node)
    {
        return GetExternalEdges(node).Concat(GetInternalEdges(node)).ToList();
    }

    private List<DependencyEdge> GetExternalEdges(DependencyNode node)
    {
        return _projectGraph.Edges.Where(edge => edge.To == node).ToList();
    }

    private List<DependencyEdge> GetInternalEdges(DependencyNode node)
    {
        CompositeDependencyNode containingFile = GetContainingFile(node);
        return containingFile.ChildGraph.Edges.Where(edge => edge.To == node).ToList();
    }

    private CompositeDependencyNode GetContainingFile(DependencyNode node)
    {
        for (DependencyNode? current = node; current is not null; current = current.Parent)
        {
            if (current is CompositeDependencyNode compositeNode && compositeNode.Blueprint is FileBlueprint)
            {
                return compositeNode;
            }
        }
        throw new InvalidOperationException("Containing file not found.");
    }
}