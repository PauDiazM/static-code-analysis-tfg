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
        List<CompositeDependencyNode> fileNodes = BuildFileDependencyNodes(files);
        DependencyGraph projectGraph = BuildProjectGraph(fileNodes);
        List<FileDependencyGraph> fileGraphs = fileNodes
            .Select(fileNode => new FileDependencyGraph(
                (FileBlueprint)fileNode.Blueprint,
                fileNode.ChildGraph))
            .ToList();

        return new DependencyAnalysisResult(
            new ProjectDependencyGraph(fileGraphs, projectGraph));
    }

    private List<CompositeDependencyNode> BuildFileDependencyNodes(
        IEnumerable<FileBlueprint> files)
    {
        ArgumentNullException.ThrowIfNull(files);

        List<FileBlueprint> fileList = files.ToList();
        dependencies.Clear();
        nodeLUT.Clear();
        
        List<CompositeDependencyNode> fileNodes = new();
        HashSet<string> paths = new(OperatingSystem.IsWindows()
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal);

        foreach (FileBlueprint file in fileList)
        {
            string path = Path.GetFullPath(file.FilePath);
            if (!paths.Add(path))
            {
                throw new ArgumentException(
                    $"A dependency graph for '{path}' already exists.", nameof(files));
            }

            fileNodes.Add(InitializeFileNode(file));
        }

        InitializeEdges();

        return fileNodes;
    }

    private static DependencyGraph BuildProjectGraph(
        IReadOnlyList<CompositeDependencyNode> fileNodes)
    {
        DependencyGraph projectGraph = new();

        foreach (CompositeDependencyNode fileNode in fileNodes)
        {
            projectGraph.AddNode(fileNode);
            foreach(var edge in fileNode.ChildGraph.Edges)
            {
                if(edge.Scope == DependencyEdgeScope.External)
                {
                    projectGraph.AddEdge(edge);
                }
            }
        }

        return projectGraph;
    }

    private CompositeDependencyNode InitializeFileNode(FileBlueprint file)
    {
        CompositeDependencyNode node = new CompositeDependencyNode(file, null);
        RecursivelyInitializeChildNodes(file, node, null, false, file);

        return node;
    }
    
    private void RecursivelyInitializeChildNodes(
        Blueprint blueprint,
        CompositeDependencyNode compositeNode,
        Blueprint? dependencySource,
        bool includeGlobalStructure = false,
        FileBlueprint? ownerFile = null)
    {
        foreach(var child in blueprint.GetChildren())
        {
            if (child is PartialNamespaceBlueprint childPartial &&
                ownerFile is not null &&
                childPartial.Location.File is not null &&
                !ReferenceEquals(childPartial.Location.File, ownerFile))
            {
                continue;
            }

            if (ownerFile is not null &&
                child is not PartialNamespaceBlueprint &&
                child is not UnifiedNamespaceBlueprint &&
                child.Location.File is not null &&
                !ReferenceEquals(child.Location.File, ownerFile))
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

            CompositeDependencyNode childContainer = compositeNode;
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

                    childContainer = AddCompositeNode(compoundType, compositeNode);
                    break;
                case MethodBlueprint method:
                    childContainer = AddCompositeNode(method, compositeNode);
                    break;
                case FunctionBlueprint function:
                    childContainer = AddCompositeNode(function, compositeNode);
                    break;
                case ConstructorBlueprint constructor:
                    childContainer = AddCompositeNode(constructor, compositeNode);
                    break;
                case DestructorBlueprint destructor:
                    childContainer = AddCompositeNode(destructor, compositeNode);
                    break;
                case FieldBlueprint field:
                    AddNode(field, compositeNode);
                    AddTypeDependency(childDependencySource, field.Type);
                    break;
                case PropertyBlueprint property:
                    childContainer = AddCompositeNode(property, compositeNode);
                    AddTypeDependency(childDependencySource, property.Type);
                    break;
                case SwitchExpressionArmBlueprint switchArm:
                    foreach (TypeReference patternType in switchArm.PatternTypes)
                    {
                        AddTypeDependency(dependencySource, patternType);
                    }
                    break;
                case StatementBlueprint statement:
                    if (childIsGlobalStructure)
                    {
                        childContainer = AddCompositeNode(statement, compositeNode);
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
                    LocalVariableBlueprint? initializedVariable =
                        blueprint is LocalVariableBlueprint local &&
                        ReferenceEquals(local.InitialValue, objectCreationExpression)
                            ? local
                            : null;
                    Blueprint? creationSource = initializedVariable ?? dependencySource;
                    if (creationSource is not null)
                    {
                        if (objectCreationExpression.InstantiatedType is
                            NamedTypeReference creationTypeReference &&
                            creationTypeReference.ResolvedType is not null &&
                            !(initializedVariable?.Type is NamedTypeReference declaredType &&
                              ReferenceEquals(declaredType.ResolvedType, creationTypeReference.ResolvedType)))
                        {
                            dependencies.Push(new PendingDependency(
                                creationSource,
                                creationTypeReference.ResolvedType,
                                DependencyEdgeType.Uses));
                        }

                        if (objectCreationExpression.Constructor is not null)
                        {
                            dependencies.Push(new PendingDependency(
                                creationSource,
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
                case LocalVariableBlueprint localVariable:
                    AddNode(localVariable, compositeNode);
                    AddTypeDependency(localVariable, localVariable.Type);
                    break;
                case ParameterBlueprint parameter:
                    AddNode(parameter, compositeNode);
                    AddTypeDependency(dependencySource, parameter.Type);
                    break;
                case VariableBlueprint variable:
                    AddTypeDependency(dependencySource, variable.Type);
                    break;
                case IdentifierExpressionBlueprint identifier:
                    if(dependencySource is not null &&
                        identifier.Declaration is not null &&
                        IsGraphNode(identifier.Declaration))
                    {
                        dependencies.Push(new PendingDependency(
                            dependencySource,
                            identifier.Declaration,
                            DependencyEdgeType.References));
                    }
                    break;
            }

            RecursivelyInitializeChildNodes(
                child,
                childContainer,
                childDependencySource,
                childIsGlobalStructure,
                ownerFile);
        }
    }

    private void AddNode(Blueprint blueprint, CompositeDependencyNode compositeNode)
    {
        if (!nodeLUT.TryGetValue(blueprint, out var node))
        {
            node = new DependencyNode(blueprint, compositeNode);
            nodeLUT.Add(blueprint, node);
        }
        else if (!ReferenceEquals(node.Parent, compositeNode))
        {
            throw new InvalidOperationException(
                $"A declaration was assigned to more than one graph: '{blueprint.GetType().Name}' '{blueprint.Id}'.");
        }

        compositeNode.ChildGraph.AddNode(node);
    }

    private CompositeDependencyNode AddCompositeNode(Blueprint blueprint, CompositeDependencyNode compositeNode)
    {
        if (!nodeLUT.TryGetValue(blueprint, out var node))
        {
            node = new CompositeDependencyNode(blueprint, compositeNode);
            nodeLUT.Add(blueprint, node);
        }
        else if (!ReferenceEquals(node.Parent, compositeNode) || node is not CompositeDependencyNode)
        {
            throw new InvalidOperationException(
                $"A declaration was assigned to more than one graph: '{blueprint.GetType().Name}' '{blueprint.Id}'.");
        }

        compositeNode.ChildGraph.AddNode(node);
        return (CompositeDependencyNode)node;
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
            PropertyBlueprint or
            VariableBlueprint;

    private static bool IsInvokedCallableMember(
        MemberAccessExpressionBlueprint memberAccessExpression) =>
        memberAccessExpression.Declaration is CallableBlueprint &&
        memberAccessExpression.Parent is InvocationExpressionBlueprint invocation &&
        ReferenceEquals(invocation.Target, memberAccessExpression);

    private void InitializeEdges()
    {
        while (dependencies.TryPop(out var dependency))
        {
            if (!nodeLUT.TryGetValue(dependency.Source, out var sourceNode))
            {
                throw new InvalidOperationException(
                    $"No graph node was created for dependency source '{dependency.Source.GetType().Name}'.");
            }

            if (!nodeLUT.TryGetValue(dependency.Target, out var targetNode))
            {
                throw new InvalidOperationException(
                    $"No graph node was created for dependency target '{dependency.Target.GetType().Name}'.");
            }

            DependencyEdge edge = new DependencyEdge(
                sourceNode,
                targetNode,
                dependency.Type,
                ReferenceEquals(GetFileNode(sourceNode), GetFileNode(targetNode))
                    ? DependencyEdgeScope.Internal
                    : DependencyEdgeScope.External);

            RecursivelyAddEdge(edge, sourceNode.Parent);
        }
    }

    private static DependencyNode GetFileNode(DependencyNode node)
    {
        while (node.Parent is not null)
        {
            node = node.Parent;
        }

        return node;
    }

    private void RecursivelyAddEdge(DependencyEdge edge, DependencyNode? sourceNode)
    {
        if (sourceNode == null)
        {
            return;
        }

        if (sourceNode is  not CompositeDependencyNode compositeNode)
            throw new ArgumentException(
                $"Expected a composite dependency node, but got '{sourceNode.GetType().Name}'.");

        compositeNode.ChildGraph.AddEdge(edge);
        RecursivelyAddEdge(edge, compositeNode.Parent);
    }

    private sealed record PendingDependency(
        Blueprint Source,
        Blueprint Target,
        DependencyEdgeType Type);
}