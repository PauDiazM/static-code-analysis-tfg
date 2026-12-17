using System.Text;
using CodeAnalysis.DependencyAnalysis.Graph;
using IR.Blueprints;
using IR.Blueprints.Callables;
using IR.Blueprints.Members;
using IR.Blueprints.Organization;
using IR.Blueprints.Types;
using IR.Blueprints.Variables;

namespace Presentation;

public sealed class DependencyGraphMermaidExporter
{
    public string Export(DependencyAnalysisResult analysis)
    {
        ArgumentNullException.ThrowIfNull(analysis);

        List<(string Title, DependencyGraph Graph)> graphs =
        [
            ("Project overview", CreateProjectOverview(analysis.ProjectGraph))
        ];
        graphs.AddRange(
            analysis.ProjectGraph.Nodes
                .OfType<CompositeDependencyNode>()
                .Where(node => node.Blueprint is FileBlueprint)
                .Select(node =>
                    (((FileBlueprint)node.Blueprint).Name, Flatten(node.ChildGraph))));

        return Export(graphs);
    }

    private static DependencyGraph CreateProjectOverview(DependencyGraph projectGraph)
    {
        DependencyGraph overview = new();
        foreach (DependencyNode node in projectGraph.Nodes)
        {
            overview.AddNode(node);
        }

        foreach (DependencyEdge edge in projectGraph.Edges
                     .DistinctBy(edge => (GetRoot(edge.From), GetRoot(edge.To), edge.Type)))
        {
            overview.AddEdge(new DependencyEdge(
                GetRoot(edge.From), GetRoot(edge.To), edge.Type, edge.Scope));
        }

        return overview;
    }

    private static DependencyNode GetRoot(DependencyNode node)
    {
        while (node.Parent is not null)
        {
            node = node.Parent;
        }

        return node;
    }

    private static DependencyGraph Flatten(DependencyGraph graph)
    {
        DependencyGraph flattened = new();
        AddNodes(graph);
        foreach (DependencyEdge edge in graph.Edges)
        {
            flattened.AddEdge(edge);
        }

        return flattened;

        void AddNodes(DependencyGraph current)
        {
            foreach (DependencyNode node in current.Nodes)
            {
                flattened.AddNode(node);
                if (node is CompositeDependencyNode composite)
                {
                    AddNodes(composite.ChildGraph);
                }
            }
        }
    }

    public string Export(string title, DependencyGraph graph)
    {
        return Export([(title, graph)]);
    }

    public string Export(IEnumerable<(string Title, DependencyGraph Graph)> graphs)
    {
        ArgumentNullException.ThrowIfNull(graphs);

        List<(string Title, DependencyGraph Graph)> graphList = graphs.ToList();
        Dictionary<Guid, CompoundTypeBlueprint> compoundTypesById = graphList
            .SelectMany(item => item.Graph.Nodes)
            .Select(node => node.Blueprint)
            .OfType<CompoundTypeBlueprint>()
            .DistinctBy(type => type.Id)
            .ToDictionary(type => type.Id);
        StringBuilder markdown = new();
        markdown.AppendLine("# Dependency graphs");

        foreach ((string title, DependencyGraph graph) in graphList)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(title);
            ArgumentNullException.ThrowIfNull(graph);

            markdown.AppendLine();
            markdown.AppendLine($"## {EscapeLabel(title)}");
            markdown.AppendLine("Calls are green, type usage is blue, inheritance is red, interface implementation is violet, and references are purple. Dashed edges point outside this file. Members are grouped by their declaring type.");
            markdown.AppendLine();
            AppendGraph(markdown, graph, compoundTypesById);
        }

        return markdown.ToString();
    }

    private static void AppendGraph(
        StringBuilder markdown,
        DependencyGraph graph,
        IReadOnlyDictionary<Guid, CompoundTypeBlueprint> compoundTypesById)
    {
        List<DependencyEdge> edges = graph.Edges
            .DistinctBy(edge => (edge.From, edge.To, edge.Type, edge.Scope))
            .OrderBy(edge => GetNodeLabel(edge.From), StringComparer.Ordinal)
            .ThenBy(edge => GetNodeLabel(edge.To), StringComparer.Ordinal)
            .ThenBy(edge => edge.Type)
            .ToList();

        List<DependencyNode> nodes = graph.Nodes
            .Concat(edges.SelectMany(edge => new[] { edge.From, edge.To }))
            .Distinct()
            .OrderBy(GetNodeLabel, StringComparer.Ordinal)
            .ThenBy(node => node.Blueprint.Id)
            .ToList();

        Dictionary<DependencyNode, string> nodeIds = nodes
            .Select((node, index) => (node, id: $"node{index}"))
            .ToDictionary(item => item.node, item => item.id);
        Dictionary<CompoundTypeBlueprint, List<DependencyNode>> membersByType = nodes
            .Where(node => node.Blueprint is IMember)
            .Select(node => (
                Node: node,
                Member: (IMember)node.Blueprint))
            .Where(item => compoundTypesById.ContainsKey(item.Member.ContainerId))
            .GroupBy(item => compoundTypesById[item.Member.ContainerId])
            .ToDictionary(
                group => group.Key,
                group => group.Select(item => item.Node).ToList());
        Dictionary<Guid, DependencyNode> typeNodesById = nodes
            .Where(node => node.Blueprint is CompoundTypeBlueprint)
            .ToDictionary(
                node => ((CompoundTypeBlueprint)node.Blueprint).Id);
        HashSet<DependencyNode> groupedNodes = [];

        markdown.AppendLine("```mermaid");
        markdown.AppendLine("flowchart LR");

        int groupIndex = 0;
        foreach (KeyValuePair<CompoundTypeBlueprint, List<DependencyNode>> group in membersByType
                     .OrderBy(item => item.Key.Name, StringComparer.Ordinal)
                     .ThenBy(item => item.Key.Id))
        {
            string groupId = $"group{groupIndex++}";
            markdown.AppendLine(
                $"    subgraph {groupId}[\"{EscapeLabel(group.Key.Name)}\"]");
            markdown.AppendLine("        direction TB");

            if (typeNodesById.TryGetValue(group.Key.Id, out DependencyNode? typeNode))
            {
                AppendNode(markdown, typeNode, nodeIds, graph, "        ");
                groupedNodes.Add(typeNode);
            }

            foreach (DependencyNode memberNode in group.Value
                         .OrderBy(GetNodeLabel, StringComparer.Ordinal)
                         .ThenBy(node => node.Blueprint.Id))
            {
                AppendNode(markdown, memberNode, nodeIds, graph, "        ");
                groupedNodes.Add(memberNode);
            }

            markdown.AppendLine("    end");
            markdown.AppendLine(
                $"    style {groupId} fill:#dbeafe,fill-opacity:0.25,stroke:#64748b,stroke-width:2px,color:#1e293b;");
        }

        foreach (DependencyNode node in nodes.Where(node => !groupedNodes.Contains(node)))
        {
            AppendNode(markdown, node, nodeIds, graph, "    ");
        }

        foreach (DependencyEdge edge in edges)
        {
            string scope = edge.Scope == DependencyEdgeScope.External
                ? " external"
                : string.Empty;

            markdown.AppendLine(
                $"    {nodeIds[edge.From]} -->|{edge.Type}{scope}| {nodeIds[edge.To]}");
        }

        for (int index = 0; index < edges.Count; index++)
        {
            DependencyEdge edge = edges[index];
            string color = edge.Type switch
            {
                DependencyEdgeType.Calls => "#16a34a",
                DependencyEdgeType.Uses => "#2563eb",
                DependencyEdgeType.Inherits => "#dc2626",
                DependencyEdgeType.Implements => "#9333ea",
                DependencyEdgeType.References => "#7c3aed",
                _ => "#64748b"
            };
            string dashStyle = edge.Scope == DependencyEdgeScope.External
                ? ",stroke-dasharray:5 5"
                : string.Empty;

            markdown.AppendLine(
                $"    linkStyle {index} stroke:{color},stroke-width:2px{dashStyle};");
        }

        markdown.AppendLine("    classDef typeNode fill:#dbeafe,stroke:#2563eb,color:#1e3a8a;");
        markdown.AppendLine("    classDef callableNode fill:#dcfce7,stroke:#16a34a,color:#14532d;");
        markdown.AppendLine("    classDef memberNode fill:#fef3c7,stroke:#d97706,color:#78350f;");
        markdown.AppendLine("    classDef fileNode fill:#e0e7ff,stroke:#4f46e5,color:#312e81;");
        markdown.AppendLine("    classDef externalNode fill:#f3f4f6,stroke:#64748b,stroke-dasharray:5 5,color:#334155;");

        markdown.AppendLine("```");
    }

    private static void AppendNode(
        StringBuilder markdown,
        DependencyNode node,
        IReadOnlyDictionary<DependencyNode, string> nodeIds,
        DependencyGraph graph,
        string indentation)
    {
        string nodeClass = graph.Nodes.Contains(node)
            ? GetNodeClass(node.Blueprint)
            : "externalNode";

        markdown.AppendLine(
            $"{indentation}{nodeIds[node]}[\"{EscapeLabel(GetNodeLabel(node))}\"]");
        markdown.AppendLine($"{indentation}class {nodeIds[node]} {nodeClass};");
    }

    private static string GetNodeLabel(DependencyNode node)
    {
        string kind = node.Blueprint switch
        {
            CompoundTypeBlueprint type => type.Kind.ToString(),
            FileBlueprint => "File",
            MethodBlueprint => "Method",
            FunctionBlueprint => "Function",
            ConstructorBlueprint => "Constructor",
            DestructorBlueprint => "Destructor",
            FieldBlueprint => "Field",
            PropertyBlueprint => "Property",
            _ => node.Blueprint.GetType().Name
        };

        string name = node.Blueprint is NamedBlueprint namedBlueprint
            ? namedBlueprint.Name
            : node.Blueprint is FileBlueprint fileBlueprint
                ? fileBlueprint.Name
                : node.Blueprint.GetType().Name;

        return $"{kind}: {name}";
    }

    private static string GetNodeClass(Blueprint blueprint) =>
        blueprint switch
        {
            FileBlueprint => "fileNode",
            CompoundTypeBlueprint => "typeNode",
            CallableBlueprint => "callableNode",
            FieldBlueprint or PropertyBlueprint => "memberNode",
            _ => "memberNode"
        };

    private static string EscapeLabel(string value) =>
        value.Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal)
            .Replace("\r", " ", StringComparison.Ordinal)
            .Replace("\n", " ", StringComparison.Ordinal);
}
