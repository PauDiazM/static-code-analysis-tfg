using CodeAnalysis.DependencyAnalysis.Graph;
using Factories.Languages;
using IR.Blueprints.Callables;
using IR.Blueprints.Expressions;
using IR.Blueprints.Location;
using IR.Blueprints.Organization;
using IR.Blueprints.References;
using IR.Blueprints.Statements;
using IR.Blueprints.Types;
using IR.Blueprints.Variables;
using IR.ReferenceResolution;
using IR.Translation.PostProcessing;
using Source;
using Xunit;

namespace NamespaceUnification.Tests;

public class DependencyGraphBuilderTests
{
    [Fact]
    public void BuildDependencyAnalysis_DoesNotIncludeDeclarationsFromAnotherFileNamespace()
    {
        FileBlueprint firstFile = new("First.cs", Language.CSharp);
        CompoundTypeBlueprint firstType = new("FirstType", CompoundTypeKind.Class);
        firstType.Location = new SourceBlueprintLocation(
            firstFile,
            new SourceSpan(10, 20),
            1,
            1,
            3,
            1);
        PartialNamespaceBlueprint firstNamespace = new("Application");
        firstNamespace.Location = new SourceBlueprintLocation(
            firstFile,
            new SourceSpan(0, 100),
            1,
            1,
            10,
            1);
        firstNamespace.AddDeclaration(firstType);
        firstFile.AddDeclaration(firstNamespace);

        FileBlueprint secondFile = new("Second.cs", Language.CSharp);
        CompoundTypeBlueprint secondType = new("SecondType", CompoundTypeKind.Class);
        secondType.Location = new SourceBlueprintLocation(
            secondFile,
            new SourceSpan(200, 20),
            1,
            1,
            3,
            1);
        PartialNamespaceBlueprint secondNamespace = new("Application");
        secondNamespace.Location = new SourceBlueprintLocation(
            secondFile,
            new SourceSpan(190, 100),
            1,
            1,
            10,
            1);
        secondNamespace.AddDeclaration(secondType);
        secondFile.AddDeclaration(secondNamespace);

        new PostProcessor().Process([firstFile, secondFile]);

        DependencyAnalysisResult result = new DependencyGraphBuilder()
            .BuildDependencyAnalysis([firstFile, secondFile]);

        Assert.DoesNotContain(
            result.FileGraphs.Single(graph => ReferenceEquals(graph.File, firstFile))
                .Graph.Nodes,
            node => ReferenceEquals(node.Blueprint, secondType));
        Assert.DoesNotContain(
            result.FileGraphs.Single(graph => ReferenceEquals(graph.File, secondFile))
                .Graph.Nodes,
            node => ReferenceEquals(node.Blueprint, firstType));
        Assert.All(
            result.FileGraphs.SelectMany(graph => graph.Graph.Nodes),
            node => Assert.IsNotType<PartialNamespaceBlueprint>(node.Blueprint));
    }

    [Fact]
    public void BuildDependencyAnalysis_DoesNotIncludeMethodBodyStatementsAsGlobalNodes()
    {
        FileBlueprint file = new("TypeDeclarations.cs", Language.CSharp);
        CompoundTypeBlueprint type = new(
            "Vehicle",
            CompoundTypeKind.Class);
        MethodBlueprint method = new(
            "Main",
            type.Id,
            new NamedTypeReference("void"));
        method.Body = new BlockStatementBlueprint();
        method.Body.AddStatement(new ExpressionStatementBlueprint
        {
            Expression = new IdentifierExpressionBlueprint("vehicle")
        });
        type.AddMethod(method);
        file.AddDeclaration(type);

        new PostProcessor().Process([file]);
        DependencyGraph graph = new DependencyGraphBuilder()
            .BuildDependencyAnalysis([file])
            .FileGraphs
            .Single()
            .Graph;

        Assert.DoesNotContain(
            graph.Nodes,
            node => node.Blueprint is BlockStatementBlueprint ||
                    node.Blueprint is ExpressionStatementBlueprint ||
                    node.Blueprint is VariableDeclarationStatementBlueprint ||
                    node.Blueprint is LoopStatementBlueprint);
    }

    [Fact]
    public void BuildDependencyAnalysis_IncludesLoopAndLocalVariableGlobalStatements()
    {
        FileBlueprint file = new("Loop.cs", Language.CSharp);

        LocalVariableBlueprint counter = new(
            "counter",
            new NamedTypeReference("int"));
        VariableDeclarationStatementBlueprint declaration = new();
        declaration.AddVariable(counter);

        LoopStatementBlueprint loop = new()
        {
            Kind = LoopKind.For,
            Body = new BlockStatementBlueprint()
        };
        loop.AddInitialization(declaration);
        file.AddGlobalStatement(loop);

        new PostProcessor().Process([file]);
        DependencyGraph graph = new DependencyGraphBuilder()
            .BuildDependencyAnalysis([file])
            .FileGraphs
            .Single()
            .Graph;

        Assert.Contains(graph.Nodes,
            node => node.Blueprint is LoopStatementBlueprint);
        Assert.Contains(graph.Nodes,
            node => node.Blueprint is VariableDeclarationStatementBlueprint);
        Assert.Contains(graph.Nodes,
            node => node.Blueprint is LocalVariableBlueprint);
    }

    [Fact]
    public void BuildDependencyAnalysis_UsesGlobalStatementsAsFileDependencies()
    {
        FileBlueprint file = new("TopLevel.cs", Language.CSharp);

        CompoundTypeBlueprint targetType = new(
            "Target",
            CompoundTypeKind.Class);
        MethodBlueprint target = new(
            "Run",
            targetType.Id,
            new NamedTypeReference("void"));
        targetType.AddMethod(target);
        file.AddDeclaration(targetType);

        MemberAccessExpressionBlueprint memberAccess = new("Run");
        memberAccess.SetDeclaration(target);
        InvocationExpressionBlueprint invocation = new()
        {
            Target = memberAccess,
            Callable = target
        };
        file.AddGlobalStatement(new ExpressionStatementBlueprint
        {
            Expression = invocation
        });

        new PostProcessor().Process([file]);
        new ReferenceResolver().Resolve([file]);

        DependencyGraph graph = new DependencyGraphBuilder()
            .BuildDependencyAnalysis([file])
            .FileGraphs
            .Single()
            .Graph;

        Assert.Contains(
            graph.Nodes,
            node => node.Blueprint is StatementBlueprint);
        Assert.Contains(
            graph.Edges,
            edge => edge.From.Blueprint is StatementBlueprint &&
                    ReferenceEquals(edge.To.Blueprint, target) &&
                    edge.Type == DependencyEdgeType.Calls);
    }

    [Fact]
    public void BuildDependencyAnalysis_DoesNotAddReferenceForInvokedCallable()
    {
        FileBlueprint file = new("Calls.cs", Language.CSharp);
        CompoundTypeBlueprint callerType = new("Caller", CompoundTypeKind.Class);
        CompoundTypeBlueprint targetType = new("Target", CompoundTypeKind.Class);
        MethodBlueprint caller = new(
            "Call",
            callerType.Id,
            new NamedTypeReference("void"));
        MethodBlueprint target = new(
            "Run",
            targetType.Id,
            new NamedTypeReference("void"));
        MemberAccessExpressionBlueprint memberAccess = new("Run");
        memberAccess.SetDeclaration(target);
        InvocationExpressionBlueprint invocation = new()
        {
            Target = memberAccess,
            Callable = target
        };
        BlockStatementBlueprint body = new();
        body.AddStatement(new ExpressionStatementBlueprint
        {
            Expression = invocation
        });
        caller.Body = body;
        callerType.AddMethod(caller);
        targetType.AddMethod(target);
        file.AddDeclaration(callerType);
        file.AddDeclaration(targetType);

        new PostProcessor().Process([file]);

        DependencyGraph graph = new DependencyGraphBuilder()
            .BuildDependencyAnalysis([file])
            .FileGraphs
            .Single()
            .Graph;

        Assert.Contains(
            graph.Edges,
            edge => ReferenceEquals(edge.From.Blueprint, caller) &&
                    ReferenceEquals(edge.To.Blueprint, target) &&
                    edge.Type == DependencyEdgeType.Calls);
        Assert.DoesNotContain(
            graph.Edges,
            edge => ReferenceEquals(edge.From.Blueprint, caller) &&
                    ReferenceEquals(edge.To.Blueprint, target) &&
                    edge.Type == DependencyEdgeType.References);
    }

    [Fact]
    public void BuildDependencyAnalysis_AssociatesFileGraphsAndAggregatesCrossFileEdges()
    {
        FileBlueprint interfaceFile = new("Contracts/IContract.cs", Language.CSharp);
        PartialNamespaceBlueprint interfaceNamespace = new("Application");
        CompoundTypeBlueprint contract = new(
            "IContract",
            CompoundTypeKind.Interface);
        interfaceNamespace.AddDeclaration(contract);
        interfaceFile.AddDeclaration(interfaceNamespace);

        FileBlueprint implementationFile = new("Services/Service.cs", Language.CSharp);
        PartialNamespaceBlueprint implementationNamespace = new("Application");
        CompoundTypeBlueprint implementation = new(
            "Service",
            CompoundTypeKind.Class);
        implementation.AddImplementedInterface(new NamedTypeReference("IContract"));
        implementationNamespace.AddDeclaration(implementation);
        implementationFile.AddDeclaration(implementationNamespace);

        PostProcessor postProcessor = new();
        postProcessor.Process([interfaceFile]);
        postProcessor.Process([implementationFile]);
        new ReferenceResolver().Resolve([interfaceFile, implementationFile]);

        DependencyAnalysisResult result = new DependencyGraphBuilder()
            .BuildDependencyAnalysis([interfaceFile, implementationFile]);

        FileDependencyGraph implementationGraph =
            result.FileGraphsByPath[Path.GetFullPath(implementationFile.FilePath)];
        Assert.Same(implementationFile, implementationGraph.File);
        Assert.Contains(
            implementationGraph.Graph.Nodes,
            node => ReferenceEquals(node.Blueprint, implementation));

        Assert.Contains(
            result.ProjectGraph.Edges,
            edge => ReferenceEquals(edge.From.Blueprint, implementationFile) &&
                    ReferenceEquals(edge.To.Blueprint, interfaceFile) &&
                    edge.Type == DependencyEdgeType.Implements &&
            edge.Scope == DependencyEdgeScope.External);
    }

    [Fact]
    public void BuildDependencyAnalysis_AggregatesMultipleDependenciesAcrossFiles()
    {
        FileBlueprint orderFile = new("Domain/Order.cs", Language.CSharp);
        CompoundTypeBlueprint order = new("Order", CompoundTypeKind.Class);
        AddToNamespace(orderFile, order);

        FileBlueprint repositoryContractFile =
            new("Contracts/IOrderRepository.cs", Language.CSharp);
        CompoundTypeBlueprint repositoryContract = new(
            "IOrderRepository",
            CompoundTypeKind.Interface);
        MethodBlueprint getOrder = new(
            "GetOrder",
            repositoryContract.Id,
            new NamedTypeReference("Order"));
        repositoryContract.AddMethod(getOrder);
        AddToNamespace(repositoryContractFile, repositoryContract);

        FileBlueprint loggerContractFile =
            new("Contracts/ILogger.cs", Language.CSharp);
        CompoundTypeBlueprint loggerContract = new(
            "ILogger",
            CompoundTypeKind.Interface);
        MethodBlueprint log = new(
            "Log",
            loggerContract.Id,
            new NamedTypeReference("void"));
        loggerContract.AddMethod(log);
        AddToNamespace(loggerContractFile, loggerContract);

        FileBlueprint repositoryFile =
            new("Persistence/OrderRepository.cs", Language.CSharp);
        CompoundTypeBlueprint repository = new(
            "OrderRepository",
            CompoundTypeKind.Class);
        repository.AddImplementedInterface(new NamedTypeReference("IOrderRepository"));
        repository.AddField(new FieldBlueprint(
            "currentOrder",
            repository.Id,
            new NamedTypeReference("Order")));
        AddToNamespace(repositoryFile, repository);

        FileBlueprint serviceFile = new("Application/OrderService.cs", Language.CSharp);
        CompoundTypeBlueprint service = new("OrderService", CompoundTypeKind.Class);
        service.AddField(new FieldBlueprint(
            "repository",
            service.Id,
            new NamedTypeReference("IOrderRepository")));
        service.AddField(new FieldBlueprint(
            "logger",
            service.Id,
            new NamedTypeReference("ILogger")));

        MethodBlueprint processOrder = new(
            "ProcessOrder",
            service.Id,
            new NamedTypeReference("void"));
        MemberAccessExpressionBlueprint getOrderAccess =
            new("GetOrder")
            {
                ParentExpression = new IdentifierExpressionBlueprint("repository")
            };
        getOrderAccess.SetDeclaration(getOrder);
        InvocationExpressionBlueprint getOrderInvocation = new()
        {
            Target = getOrderAccess,
            Callable = getOrder
        };
        MemberAccessExpressionBlueprint logAccess =
            new("Log")
            {
                ParentExpression = new IdentifierExpressionBlueprint("logger")
            };
        logAccess.SetDeclaration(log);
        InvocationExpressionBlueprint logInvocation = new()
        {
            Target = logAccess,
            Callable = log
        };
        BlockStatementBlueprint body = new();
        body.AddStatement(new ExpressionStatementBlueprint
        {
            Expression = getOrderInvocation
        });
        body.AddStatement(new ExpressionStatementBlueprint
        {
            Expression = logInvocation
        });
        body.AddStatement(new ExpressionStatementBlueprint
        {
            Expression = new ObjectCreationExpressionBlueprint(
                new NamedTypeReference("Order"))
        });
        processOrder.Body = body;
        service.AddMethod(processOrder);
        AddToNamespace(serviceFile, service);

        FileBlueprint[] files =
        [
            orderFile,
            repositoryContractFile,
            loggerContractFile,
            repositoryFile,
            serviceFile
        ];
        PostProcessor postProcessor = new();
        foreach (FileBlueprint file in files)
        {
            postProcessor.Process([file]);
        }

        new ReferenceResolver().Resolve(files);

        DependencyAnalysisResult analysis = new DependencyGraphBuilder()
            .BuildDependencyAnalysis(files);
        DependencyGraph projectGraph = analysis.ProjectGraph;

        Assert.Equal(5, projectGraph.Nodes.Count);
        Assert.Equal(7, projectGraph.Edges.Count);
        AssertProjectEdge(
            repositoryFile,
            repositoryContractFile,
            DependencyEdgeType.Implements);
        AssertProjectEdge(repositoryFile, orderFile, DependencyEdgeType.Uses);
        AssertProjectEdge(serviceFile, repositoryContractFile, DependencyEdgeType.Uses);
        AssertProjectEdge(serviceFile, repositoryContractFile, DependencyEdgeType.Calls);
        AssertProjectEdge(serviceFile, loggerContractFile, DependencyEdgeType.Uses);
        AssertProjectEdge(serviceFile, loggerContractFile, DependencyEdgeType.Calls);
        AssertProjectEdge(serviceFile, orderFile, DependencyEdgeType.Uses);

        void AssertProjectEdge(
            FileBlueprint from,
            FileBlueprint to,
            DependencyEdgeType type)
        {
            Assert.Contains(
                projectGraph.Edges,
                edge => ReferenceEquals(edge.From.Blueprint, from) &&
                        ReferenceEquals(edge.To.Blueprint, to) &&
                        edge.Type == type &&
                        edge.Scope == DependencyEdgeScope.External);
        }

        static void AddToNamespace(
            FileBlueprint file,
            CompoundTypeBlueprint type)
        {
            PartialNamespaceBlueprint namespaceBlueprint = new("Application");
            namespaceBlueprint.AddDeclaration(type);
            file.AddDeclaration(namespaceBlueprint);
        }
    }

    [Fact]
    public void BuildDependencyAnalysis_HandlesInternalAndExternalDependenciesInLargerFiles()
    {
        FileBlueprint itemFile = new("Domain/StockItem.cs", Language.CSharp);
        CompoundTypeBlueprint item = new("StockItem", CompoundTypeKind.Class);
        item.AddField(new FieldBlueprint(
            "sku",
            item.Id,
            new NamedTypeReference("string")));
        item.AddField(new FieldBlueprint(
            "quantity",
            item.Id,
            new NamedTypeReference("int")));
        MethodBlueprint isAvailable = new(
            "IsAvailable",
            item.Id,
            new NamedTypeReference("bool"));
        MethodBlueprint reserve = new(
            "Reserve",
            item.Id,
            new NamedTypeReference("void"));
        AddCall(reserve, isAvailable, "this");
        item.AddMethod(isAvailable);
        item.AddMethod(reserve);
        AddToNamespace(itemFile, item);

        FileBlueprint contractFile =
            new("Contracts/IStockRepository.cs", Language.CSharp);
        CompoundTypeBlueprint repositoryContract = new(
            "IStockRepository",
            CompoundTypeKind.Interface);
        repositoryContract.AddMethod(new MethodBlueprint(
            "Find",
            repositoryContract.Id,
            new NamedTypeReference("StockItem")));
        MethodBlueprint repositorySave = new(
            "Save",
            repositoryContract.Id,
            new NamedTypeReference("void"));
        repositoryContract.AddMethod(repositorySave);
        CompoundTypeBlueprint auditorContract = new(
            "IStockAuditor",
            CompoundTypeKind.Interface);
        MethodBlueprint audit = new(
            "Audit",
            auditorContract.Id,
            new NamedTypeReference("void"));
        auditorContract.AddMethod(audit);
        AddToNamespace(contractFile, repositoryContract);
        AddToNamespace(contractFile, auditorContract);

        FileBlueprint repositoryFile =
            new("Infrastructure/StockRepository.cs", Language.CSharp);
        CompoundTypeBlueprint repository = new(
            "StockRepository",
            CompoundTypeKind.Class);
        repository.AddImplementedInterface(new NamedTypeReference("IStockRepository"));
        repository.AddField(new FieldBlueprint(
            "auditor",
            repository.Id,
            new NamedTypeReference("IStockAuditor")));
        MethodBlueprint find = new(
            "Find",
            repository.Id,
            new NamedTypeReference("StockItem"));
        MethodBlueprint save = new(
            "Save",
            repository.Id,
            new NamedTypeReference("void"));
        MethodBlueprint normalize = new(
            "Normalize",
            repository.Id,
            new NamedTypeReference("void"));
        AddCall(save, normalize, "this");
        AddCall(save, audit, "auditor");
        repository.AddMethod(find);
        repository.AddMethod(save);
        repository.AddMethod(normalize);
        AddToNamespace(repositoryFile, repository);

        FileBlueprint serviceFile =
            new("Application/StockService.cs", Language.CSharp);
        CompoundTypeBlueprint service = new(
            "StockService",
            CompoundTypeKind.Class);
        service.AddField(new FieldBlueprint(
            "repository",
            service.Id,
            new NamedTypeReference("IStockRepository")));
        service.AddField(new FieldBlueprint(
            "currentItem",
            service.Id,
            new NamedTypeReference("StockItem")));
        MethodBlueprint store = new(
            "Store",
            service.Id,
            new NamedTypeReference("void"));
        MethodBlueprint validate = new(
            "Validate",
            service.Id,
            new NamedTypeReference("bool"));
        AddCall(store, validate, "this");
        AddCall(store, repositorySave, "repository");
        service.AddMethod(store);
        service.AddMethod(validate);
        AddToNamespace(serviceFile, service);

        FileBlueprint[] files =
        [
            itemFile,
            contractFile,
            repositoryFile,
            serviceFile
        ];
        PostProcessor postProcessor = new();
        foreach (FileBlueprint file in files)
        {
            postProcessor.Process([file]);
        }

        new ReferenceResolver().Resolve(files);

        DependencyAnalysisResult analysis = new DependencyGraphBuilder()
            .BuildDependencyAnalysis(files);

        Assert.Equal(4, analysis.ProjectGraph.Nodes.Count);
        Assert.All(analysis.FileGraphs, fileGraph =>
            Assert.True(fileGraph.Graph.Nodes.Count >= 5));
        Assert.Contains(
            analysis.FileGraphs.SelectMany(fileGraph => fileGraph.Graph.Edges),
            edge => edge.Scope == DependencyEdgeScope.Internal &&
                    ReferenceEquals(edge.From.Blueprint, reserve) &&
                    ReferenceEquals(edge.To.Blueprint, isAvailable));
        Assert.Contains(
            analysis.FileGraphs.SelectMany(fileGraph => fileGraph.Graph.Edges),
            edge => edge.Scope == DependencyEdgeScope.External &&
                    ReferenceEquals(edge.From.Blueprint, save) &&
                    ReferenceEquals(edge.To.Blueprint, audit));
        Assert.Contains(
            analysis.ProjectGraph.Edges,
            edge => ReferenceEquals(edge.From.Blueprint, serviceFile) &&
                    ReferenceEquals(edge.To.Blueprint, contractFile) &&
                    edge.Type == DependencyEdgeType.Calls &&
                    edge.Scope == DependencyEdgeScope.External);
        Assert.Contains(
            analysis.ProjectGraph.Edges,
            edge => ReferenceEquals(edge.From.Blueprint, serviceFile) &&
                    ReferenceEquals(edge.To.Blueprint, itemFile) &&
                    edge.Type == DependencyEdgeType.Uses &&
                    edge.Scope == DependencyEdgeScope.External);

        static void AddToNamespace(
            FileBlueprint file,
            CompoundTypeBlueprint type)
        {
            PartialNamespaceBlueprint namespaceBlueprint = new("Inventory");
            namespaceBlueprint.AddDeclaration(type);
            file.AddDeclaration(namespaceBlueprint);
        }

        static void AddCall(
            MethodBlueprint caller,
            MethodBlueprint target,
            string receiver)
        {
            MemberAccessExpressionBlueprint memberAccess =
                new(target.Name)
                {
                    ParentExpression = new IdentifierExpressionBlueprint(receiver)
                };
            memberAccess.SetDeclaration(target);
            InvocationExpressionBlueprint invocation = new()
            {
                Target = memberAccess,
                Callable = target
            };
            BlockStatementBlueprint body = caller.Body as BlockStatementBlueprint
                ?? new BlockStatementBlueprint();
            body.AddStatement(new ExpressionStatementBlueprint
            {
                Expression = invocation
            });
            caller.Body = body;
        }
    }

    [Fact]
    public void BuildDependencyAnalysis_CreatesInheritanceAndImplementationEdges()
    {
        FileBlueprint file = new("Types.cs", Language.CSharp);
        PartialNamespaceBlueprint namespaceBlueprint = new("Application");
        CompoundTypeBlueprint baseType = new("BaseType", CompoundTypeKind.Class);
        CompoundTypeBlueprint contract = new("IContract", CompoundTypeKind.Interface);
        CompoundTypeBlueprint anotherContract = new(
            "IAnotherContract",
            CompoundTypeKind.Interface);
        CompoundTypeBlueprint derivedType = new("DerivedType", CompoundTypeKind.Class);
        CompoundTypeBlueprint derivedContract = new(
            "IDerivedContract",
            CompoundTypeKind.Interface);
        NamedTypeReference baseTypeReference = new("BaseType");
        NamedTypeReference contractReference = new("IContract");
        NamedTypeReference anotherContractReference = new("IAnotherContract");
        NamedTypeReference derivedContractBaseReference = new("IContract");

        derivedType.AddBaseType(baseTypeReference);
        derivedType.AddBaseType(contractReference);
        derivedType.AddImplementedInterface(anotherContractReference);
        derivedContract.AddImplementedInterface(derivedContractBaseReference);
        namespaceBlueprint.AddDeclaration(baseType);
        namespaceBlueprint.AddDeclaration(contract);
        namespaceBlueprint.AddDeclaration(anotherContract);
        namespaceBlueprint.AddDeclaration(derivedType);
        namespaceBlueprint.AddDeclaration(derivedContract);
        file.AddDeclaration(namespaceBlueprint);

        new PostProcessor().Process([file]);
        new ReferenceResolver().Resolve([file]);

        DependencyGraph graph = new DependencyGraphBuilder()
            .BuildDependencyAnalysis([file])
            .FileGraphs
            .Single()
            .Graph;

        Assert.Contains(
            graph.Edges,
            edge => ReferenceEquals(edge.From.Blueprint, derivedType) &&
                    ReferenceEquals(edge.To.Blueprint, baseType) &&
                    edge.Type == DependencyEdgeType.Inherits);
        Assert.Contains(
            graph.Edges,
            edge => ReferenceEquals(edge.From.Blueprint, derivedType) &&
                    ReferenceEquals(edge.To.Blueprint, contract) &&
                    edge.Type == DependencyEdgeType.Implements);
        Assert.Contains(
            graph.Edges,
            edge => ReferenceEquals(edge.From.Blueprint, derivedType) &&
                    ReferenceEquals(edge.To.Blueprint, anotherContract) &&
                    edge.Type == DependencyEdgeType.Implements);
        Assert.Contains(
            graph.Edges,
            edge => ReferenceEquals(edge.From.Blueprint, derivedContract) &&
                    ReferenceEquals(edge.To.Blueprint, contract) &&
                    edge.Type == DependencyEdgeType.Inherits);
    }
}
