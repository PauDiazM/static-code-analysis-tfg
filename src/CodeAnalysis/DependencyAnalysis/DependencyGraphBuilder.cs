using IR.Blueprints;
using IR.Blueprints.Callables;
using IR.Blueprints.Expressions;
using IR.Blueprints.Members;
using IR.Blueprints.Organization;
using IR.Blueprints.References;
using IR.Blueprints.Statements;
using IR.Blueprints.Types;
using IR.Blueprints.Variables;

namespace CodeAnalysis.DependencyAnalysis.Graph;

public class DependencyGraphBuilder
{
    private readonly Stack<PendingDependency> dependencies = new();
    private readonly Dictionary<Blueprint, DependencyNode> nodeLUT = new(); 

    public DependencyAnalysisResult BuildDependencyAnalysis(
        IEnumerable<FileBlueprint> files)
    {
        List<FileDependencyGraph> fileGraphs = BuildFileDependencyGraphs(files);
        DependencyGraph projectGraph = BuildProjectGraph(fileGraphs);

        return new DependencyAnalysisResult(projectGraph, fileGraphs);
    }

    private List<FileDependencyGraph> BuildFileDependencyGraphs(
        IEnumerable<FileBlueprint> files)
    {
        ArgumentNullException.ThrowIfNull(files);

        List<FileBlueprint> fileList = files.ToList();
        dependencies.Clear();
        nodeLUT.Clear();
        
        List<DependencyGraph> graphs = new();

        foreach (FileBlueprint file in fileList)
        {
            graphs.Add(InitializeGraph(file));
        }

        for (int index = graphs.Count - 1; index >= 0; index--)
        {
            InitializeEdges(graphs[index]);
        }

        return fileList
            .Zip(graphs, (file, graph) => new FileDependencyGraph(file, graph))
            .ToList();
    }

    private static DependencyGraph BuildProjectGraph(
        IReadOnlyList<FileDependencyGraph> fileGraphs)
    {
        DependencyGraph projectGraph = new();
        Dictionary<FileBlueprint, DependencyNode> fileNodes =
            new(ReferenceEqualityComparer.Instance);
        Dictionary<Blueprint, FileBlueprint> owningFileByNodeBlueprint =
            new(ReferenceEqualityComparer.Instance);

        foreach (FileDependencyGraph fileGraph in fileGraphs)
        {
            DependencyNode fileNode = new DependencyNode(fileGraph.File);
            fileNodes.Add(fileGraph.File, fileNode);
            projectGraph.AddNode(fileNode);

            foreach (DependencyNode node in fileGraph.Graph.Nodes)
            {
                if (owningFileByNodeBlueprint.TryGetValue(
                        node.Blueprint,
                        out FileBlueprint? existingFile) &&
                    !ReferenceEquals(existingFile, fileGraph.File))
                {
                    throw new InvalidOperationException(
                        "A declaration was assigned to more than one file graph.");
                }

                owningFileByNodeBlueprint[node.Blueprint] = fileGraph.File;
            }
        }

        HashSet<(FileBlueprint Source, FileBlueprint Target, DependencyEdgeType Type)>
            addedEdges = [];

        foreach (FileDependencyGraph fileGraph in fileGraphs)
        {
            foreach (DependencyEdge edge in fileGraph.Graph.Edges)
            {
                if (!owningFileByNodeBlueprint.TryGetValue(
                        edge.To.Blueprint,
                        out FileBlueprint? targetFile))
                {
                    throw new InvalidOperationException(
                        $"No file graph owns dependency target '{edge.To.Blueprint.GetType().Name}'.");
                }

                if (ReferenceEquals(fileGraph.File, targetFile))
                {
                    continue;
                }

                var edgeKey = (fileGraph.File, targetFile, edge.Type);
                if (addedEdges.Add(edgeKey))
                {
                    projectGraph.AddEdge(new DependencyEdge(
                        fileNodes[fileGraph.File],
                        fileNodes[targetFile],
                        edge.Type,
                        DependencyEdgeScope.External));
                }
            }
        }

        return projectGraph;
    }

    private DependencyGraph InitializeGraph(FileBlueprint file)
    {
        DependencyGraph graph = new DependencyGraph();
        RecursivelyInitializeChildNodes(file, graph, null, false, file);

        return graph;
    }
    
    private void RecursivelyInitializeChildNodes(
        Blueprint blueprint,
        DependencyGraph graph,
        Blueprint? dependencySource,
        bool includeGlobalStructure = false,
        FileBlueprint? ownerFile = null)
    {
        foreach(var child in blueprint.GetChildren())
        {
            if (blueprint is NamespaceBlueprint namespaceBlueprint &&
                ownerFile is not null &&
                child is not NamespaceBlueprint &&
                !DeclarationBelongsToFile(namespaceBlueprint, child, ownerFile))
            {
                continue;
            }

            bool childIsGlobalStructure =
                includeGlobalStructure ||
                (blueprint is FileBlueprint &&
                 ((FileBlueprint)blueprint).GlobalStatements
                     .Contains(child, ReferenceEqualityComparer.Instance));

            Blueprint? childDependencySource = IsGraphNode(child)
                ? child
                : dependencySource;
            if (childIsGlobalStructure && child is StatementBlueprint)
            {
                childDependencySource = child;
            }

            switch(child)
            {
                // Add nodes that define a type/callable
                case CompoundTypeBlueprint compoundType:
                    foreach (TypeReference @interface in compoundType.ImplementedInterfaces)
                    {
                        AddCompoundTypeDependency(
                            compoundType,
                            @interface,
                            DependencyEdgeType.Implements);
                    }

                    foreach (TypeReference baseType in compoundType.BaseTypes)
                    {
                        AddCompoundTypeDependency(
                            compoundType,
                            baseType,
                            DependencyEdgeType.Inherits);
                    }

                    AddNode(compoundType, graph);
                    break;
                case MethodBlueprint method:
                    AddNode(method, graph);
                    break;
                case FunctionBlueprint function:
                    AddNode(function, graph);
                    break;
                case ConstructorBlueprint constructor:
                    AddNode(constructor, graph);
                    break;
                case DestructorBlueprint destructor:
                    AddNode(destructor, graph);
                    break;
                case FieldBlueprint field:
                    AddNode(field, graph);
                    AddTypeDependency(childDependencySource, field.Type);
                    break;
                case PropertyBlueprint property:
                    AddNode(property, graph);
                    AddTypeDependency(childDependencySource, property.Type);
                    break;
                case StatementBlueprint statement:
                    if (childIsGlobalStructure)
                    {
                        AddNode(statement, graph);
                    }
                    break;
                
                // Save dependencies for future resolution
                case InvocationExpressionBlueprint invocationExpression:
                    if (dependencySource is not null && invocationExpression.Callable is not null)
                    {
                        dependencies.Push(new PendingDependency(
                            dependencySource,
                            invocationExpression.Callable,
                            DependencyEdgeType.Calls));
                    }
                    break;
                case ObjectCreationExpressionBlueprint objectCreationExpression:
                    if (dependencySource is not null)
                    {
                        if (objectCreationExpression.InstantiatedType is
                            NamedTypeReference creationTypeReference &&
                            creationTypeReference.ResolvedType is not null)
                        {
                            dependencies.Push(new PendingDependency(
                                dependencySource,
                                creationTypeReference.ResolvedType,
                                DependencyEdgeType.Uses));
                        }

                        if (objectCreationExpression.Constructor is not null)
                        {
                            dependencies.Push(new PendingDependency(
                                dependencySource,
                                objectCreationExpression.Constructor,
                                DependencyEdgeType.Calls));
                        }
                    }
                    break;
                case MemberAccessExpressionBlueprint memberAccessExpression:
                    if (dependencySource is not null &&
                        memberAccessExpression.Declaration is not null &&
                        IsGraphNode(memberAccessExpression.Declaration) &&
                        !IsInvokedCallableMember(memberAccessExpression))
                    {
                        dependencies.Push(new PendingDependency(
                            dependencySource,
                            memberAccessExpression.Declaration,
                            DependencyEdgeType.References));
                    }
                    break;
                case VariableBlueprint variable:
                    if (childIsGlobalStructure)
                    {
                        AddNode(variable, graph);
                    }
                    AddTypeDependency(dependencySource, variable.Type);
                    break;
            }

            RecursivelyInitializeChildNodes(
                child,
                graph,
                childDependencySource,
                childIsGlobalStructure,
                ownerFile);
        }
    }

    private static bool DeclarationBelongsToFile(
        NamespaceBlueprint namespaceBlueprint,
        Blueprint declaration,
        FileBlueprint file)
    {
        if (namespaceBlueprint.TryGetDeclarationFile(
                declaration,
                out FileBlueprint? declarationFile))
        {
            return ReferenceEquals(declarationFile, file);
        }

        if (namespaceBlueprint.Declarations.Contains(
                declaration,
                ReferenceEqualityComparer.Instance))
        {
            return namespaceBlueprint.SourceLocations.Any(location =>
                ReferenceEquals(location.File, file) &&
                location.Span == declaration.Location.Span);
        }

        if (namespaceBlueprint.SourceLocations.Count == 0)
        {
            return !ReferenceEquals(declaration.Location.File, null) &&
                   ReferenceEquals(declaration.Location.File, file);
        }

        return namespaceBlueprint.SourceLocations.Any(location =>
            ReferenceEquals(location.File, file) &&
            location.Span == declaration.Location.Span);
    }

    private void AddNode(Blueprint blueprint, DependencyGraph graph)
    {
        if (!nodeLUT.TryGetValue(blueprint, out var node))
        {
            node = new DependencyNode(blueprint);
            nodeLUT.Add(blueprint, node);
        }

        graph.AddNode(node);
    }

    private void AddTypeDependency(
        Blueprint? source,
        TypeReference type,
        DependencyEdgeType edgeType = DependencyEdgeType.Uses)
    {
        if (source is not null &&
            type is NamedTypeReference typeReference &&
            typeReference.ResolvedType is not null)
        {
            dependencies.Push(new PendingDependency(
                source,
                typeReference.ResolvedType,
                edgeType));
        }
    }

    private void AddCompoundTypeDependency(
        CompoundTypeBlueprint source,
        TypeReference type,
        DependencyEdgeType fallbackEdgeType)
    {
        DependencyEdgeType edgeType = source.Kind == CompoundTypeKind.Interface
            ? DependencyEdgeType.Inherits
            : type is NamedTypeReference
                {
                    ResolvedType.Kind: CompoundTypeKind.Interface
                }
                ? DependencyEdgeType.Implements
                : fallbackEdgeType;

        AddTypeDependency(source, type, edgeType);
    }

    private static bool IsGraphNode(Blueprint blueprint) =>
        blueprint is CompoundTypeBlueprint or
            MethodBlueprint or
            FunctionBlueprint or
            ConstructorBlueprint or
            DestructorBlueprint or
            FieldBlueprint or
            PropertyBlueprint;

    private static bool IsInvokedCallableMember(
        MemberAccessExpressionBlueprint memberAccessExpression) =>
        memberAccessExpression.Declaration is CallableBlueprint &&
        memberAccessExpression.Parent is InvocationExpressionBlueprint invocation &&
        ReferenceEquals(invocation.Target, memberAccessExpression);

    private void InitializeEdges(DependencyGraph graph)
    {
        while (dependencies.TryPeek(out var dependency))
        {
            if (!nodeLUT.TryGetValue(dependency.Source, out var sourceNode))
            {
                throw new InvalidOperationException(
                    $"No graph node was created for dependency source '{dependency.Source.GetType().Name}'.");
            }

            if (!graph.Nodes.Contains(sourceNode))
            {
                return;
            }

            if (!nodeLUT.TryGetValue(dependency.Target, out var targetNode))
            {
                throw new InvalidOperationException(
                    $"No graph node was created for dependency target '{dependency.Target.GetType().Name}'.");
            }

            dependencies.Pop();
            graph.AddEdge(new DependencyEdge(
                sourceNode,
                targetNode,
                dependency.Type,
                graph.Nodes.Contains(targetNode)
                    ? DependencyEdgeScope.Internal
                    : DependencyEdgeScope.External));
        }
    }

    private sealed record PendingDependency(
        Blueprint Source,
        Blueprint Target,
        DependencyEdgeType Type);
}