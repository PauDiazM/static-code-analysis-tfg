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
using Parsers.Roslyn;
using Source;
using Translation;
using Xunit;

namespace NamespaceUnification.Tests;

public class DependencyGraphBuilderTests
{
    [Fact]
    public void BuildDependencyAnalysis_RejectsDuplicateFilePaths()
    {
        FileBlueprint first = new("Duplicate.cs", Language.CSharp);
        FileBlueprint second = new("./Duplicate.cs", Language.CSharp);

        Assert.Throws<ArgumentException>(() =>
            new DependencyGraphBuilder().BuildDependencyAnalysis([first, second]));
    }

    [Fact]
    public void BuildDependencyAnalysis_NestsNodesAndPropagatesOriginalEdges()
    {
        FileBlueprint sourceFile = new("Source.cs", Language.CSharp);
        FileBlueprint targetFile = new("Target.cs", Language.CSharp);
        CompoundTypeBlueprint sourceType = new("Source", CompoundTypeKind.Class);
        CompoundTypeBlueprint targetType = new("Target", CompoundTypeKind.Class);
        FieldBlueprint field = new("value", sourceType.Id, new NamedTypeReference("int"));
        MethodBlueprint caller = new("Call", sourceType.Id, new NamedTypeReference("void"));
        MethodBlueprint local = new("Local", sourceType.Id, new NamedTypeReference("void"));
        MethodBlueprint remote = new("Remote", targetType.Id, new NamedTypeReference("void"));
        sourceType.AddField(field);
        sourceType.AddMethod(caller);
        sourceType.AddMethod(local);
        targetType.AddMethod(remote);
        sourceFile.AddDeclaration(sourceType);
        targetFile.AddDeclaration(targetType);
        BlockStatementBlueprint body = new();
        body.AddStatement(new ExpressionStatementBlueprint
        {
            Expression = new InvocationExpressionBlueprint { Callable = local }
        });
        body.AddStatement(new ExpressionStatementBlueprint
        {
            Expression = new InvocationExpressionBlueprint { Callable = remote }
        });
        caller.Body = body;

        DependencyAnalysisResult result = new DependencyGraphBuilder()
            .BuildDependencyAnalysis([sourceFile, targetFile]);

        CompositeDependencyNode fileNode = GetFileNode(result, sourceFile);
        FileDependencyGraph sourceFileGraph = Assert.Single(
            result.ProjectGraph.FileGraphs,
            fileGraph => ReferenceEquals(fileGraph.File, sourceFile));
        Assert.Same(fileNode.ChildGraph, sourceFileGraph.Graph);
        Assert.Equal(2, result.ProjectGraph.FileGraphs.Count);

        CompositeDependencyNode typeNode = Assert.IsType<CompositeDependencyNode>(
            Assert.Single(fileNode.ChildGraph.Nodes, node => ReferenceEquals(node.Blueprint, sourceType)));
        CompositeDependencyNode callerNode = Assert.IsType<CompositeDependencyNode>(
            Assert.Single(typeNode.ChildGraph.Nodes, node => ReferenceEquals(node.Blueprint, caller)));
        DependencyNode fieldNode = Assert.Single(typeNode.ChildGraph.Nodes,
            node => ReferenceEquals(node.Blueprint, field));
        Assert.IsType<DependencyNode>(fieldNode);
        Assert.Same(fileNode, typeNode.Parent);
        Assert.Same(typeNode, callerNode.Parent);
        Assert.Same(typeNode, fieldNode.Parent);
        Assert.DoesNotContain(fileNode.ChildGraph.Nodes, node => ReferenceEquals(node, callerNode));

        DependencyEdge internalEdge = Assert.Single(typeNode.ChildGraph.Edges,
            edge => ReferenceEquals(edge.From.Blueprint, caller) && ReferenceEquals(edge.To.Blueprint, local));
        DependencyEdge externalEdge = Assert.Single(typeNode.ChildGraph.Edges,
            edge => ReferenceEquals(edge.From.Blueprint, caller) && ReferenceEquals(edge.To.Blueprint, remote));
        Assert.Equal(DependencyEdgeScope.Internal, internalEdge.Scope);
        Assert.Equal(DependencyEdgeScope.External, externalEdge.Scope);
        Assert.Contains(internalEdge, fileNode.ChildGraph.Edges);
        Assert.Contains(externalEdge, fileNode.ChildGraph.Edges);
        Assert.DoesNotContain(internalEdge, result.ProjectGraph.Edges);
        Assert.Same(externalEdge, Assert.Single(result.ProjectGraph.Edges));
    }

    [Fact]
    public void BuildDependencyAnalysis_PropagatesNestedGlobalStatementEdges()
    {
        FileBlueprint file = new("Global.cs", Language.CSharp);
        CompoundTypeBlueprint type = new("Target", CompoundTypeKind.Class);
        MethodBlueprint target = new("Run", type.Id, new NamedTypeReference("void"));
        type.AddMethod(target);
        file.AddDeclaration(type);
        ExpressionStatementBlueprint statement = new()
        {
            Expression = new InvocationExpressionBlueprint { Callable = target }
        };
        BlockStatementBlueprint block = new();
        block.AddStatement(statement);
        file.AddGlobalStatement(block);

        DependencyAnalysisResult result = new DependencyGraphBuilder().BuildDependencyAnalysis([file]);
        CompositeDependencyNode fileNode = GetFileNode(result, file);
        CompositeDependencyNode blockNode = Assert.IsType<CompositeDependencyNode>(
            Assert.Single(fileNode.ChildGraph.Nodes, node => ReferenceEquals(node.Blueprint, block)));
        DependencyNode statementNode = Assert.Single(blockNode.ChildGraph.Nodes,
            node => ReferenceEquals(node.Blueprint, statement));
        Assert.Same(blockNode, statementNode.Parent);
        DependencyEdge edge = Assert.Single(blockNode.ChildGraph.Edges);
        Assert.Same(statementNode, edge.From);
        Assert.Equal(DependencyEdgeScope.Internal, edge.Scope);
        Assert.Same(edge, Assert.Single(fileNode.ChildGraph.Edges));
        Assert.Empty(result.ProjectGraph.Edges);
    }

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
            Descendants(GetFileNode(result, firstFile).ChildGraph),
            node => ReferenceEquals(node.Blueprint, secondType));
        Assert.DoesNotContain(
            Descendants(GetFileNode(result, secondFile).ChildGraph),
            node => ReferenceEquals(node.Blueprint, firstType));
        Assert.All(
            result.ProjectGraph.Nodes.OfType<CompositeDependencyNode>()
                .SelectMany(node => Descendants(node.ChildGraph)),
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
        DependencyGraph graph = GetFileNode(new DependencyGraphBuilder()
            .BuildDependencyAnalysis([file]), file).ChildGraph;

        Assert.DoesNotContain(
            Descendants(graph),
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
        DependencyGraph graph = GetFileNode(new DependencyGraphBuilder()
            .BuildDependencyAnalysis([file]), file).ChildGraph;

        Assert.Contains(Descendants(graph),
            node => node.Blueprint is LoopStatementBlueprint);
        Assert.Contains(Descendants(graph),
            node => node.Blueprint is VariableDeclarationStatementBlueprint);
        Assert.Contains(Descendants(graph),
            node => node.Blueprint is LocalVariableBlueprint);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void BuildDependencyAnalysis_AttributesDirectObjectCreationToLocalVariable(
        bool globalStatement, bool differentDeclaredType)
    {
        FileBlueprint sourceFile = new("Source.cs", Language.CSharp);
        FileBlueprint targetFile = new("Vehicle.cs", Language.CSharp);
        CompoundTypeBlueprint target = new("Vehicle", CompoundTypeKind.Class);
        CompoundTypeBlueprint baseType = new("Transport", CompoundTypeKind.Class);
        ConstructorBlueprint constructor = new("Vehicle", target.Id, new NamedTypeReference("void"));
        target.AddConstructor(constructor);
        targetFile.AddDeclaration(target);
        targetFile.AddDeclaration(baseType);
        CompoundTypeBlueprint declaredType = differentDeclaredType ? baseType : target;

        LocalVariableBlueprint variable = new(
            "vehicle",
            new NamedTypeReference(declaredType.Name) { ResolvedType = declaredType })
        {
            InitialValue = new ObjectCreationExpressionBlueprint(
                new NamedTypeReference("Vehicle") { ResolvedType = target })
            {
                Constructor = constructor
            }
        };
        VariableDeclarationStatementBlueprint declaration = new();
        declaration.AddVariable(variable);

        MethodBlueprint? method = null;
        if (globalStatement)
        {
            sourceFile.AddGlobalStatement(declaration);
        }
        else
        {
            CompoundTypeBlueprint source = new("Program", CompoundTypeKind.Class);
            method = new MethodBlueprint("Main", source.Id, new NamedTypeReference("void"));
            method.Body = new BlockStatementBlueprint();
            method.Body.AddStatement(declaration);
            source.AddMethod(method);
            sourceFile.AddDeclaration(source);
        }

        DependencyAnalysisResult result = new DependencyGraphBuilder()
            .BuildDependencyAnalysis([sourceFile, targetFile]);
        CompositeDependencyNode fileNode = GetFileNode(result, sourceFile);
        DependencyNode variableNode = Assert.Single(Descendants(fileNode.ChildGraph),
            node => ReferenceEquals(node.Blueprint, variable));
        Assert.Same(globalStatement ? declaration : method, variableNode.Parent!.Blueprint);

        DependencyEdge declaredTypeEdge = Assert.Single(fileNode.ChildGraph.Edges,
            edge => ReferenceEquals(edge.From.Blueprint, variable) &&
                    ReferenceEquals(edge.To.Blueprint, declaredType) &&
                    edge.Type == DependencyEdgeType.Uses);
        Assert.Equal(DependencyEdgeScope.External, declaredTypeEdge.Scope);

        DependencyEdge creationEdge = Assert.Single(fileNode.ChildGraph.Edges,
            edge => ReferenceEquals(edge.From.Blueprint, variable) &&
                    ReferenceEquals(edge.To.Blueprint, target) &&
                    edge.Type == DependencyEdgeType.Uses);
        Assert.Equal(DependencyEdgeType.Uses, creationEdge.Type);
        Assert.Equal(DependencyEdgeScope.External, creationEdge.Scope);
        Assert.Single(fileNode.ChildGraph.Edges,
            edge => ReferenceEquals(edge.From.Blueprint, variable) &&
                    ReferenceEquals(edge.To.Blueprint, constructor) &&
                    edge.Type == DependencyEdgeType.Calls);
        Assert.DoesNotContain(fileNode.ChildGraph.Edges,
            edge => ReferenceEquals(edge.From.Blueprint, globalStatement ? declaration : method) &&
                    (ReferenceEquals(edge.To.Blueprint, target) ||
                     ReferenceEquals(edge.To.Blueprint, constructor)));
        Assert.Contains(declaredTypeEdge, result.ProjectGraph.Edges);
        Assert.Contains(creationEdge, result.ProjectGraph.Edges);
    }

    [Fact]
    public void BuildDependencyAnalysis_KeepsOtherCreationsAndArgumentsOnEnclosingMethod()
    {
        FileBlueprint file = new("Source.cs", Language.CSharp);
        CompoundTypeBlueprint program = new("Program", CompoundTypeKind.Class);
        CompoundTypeBlueprint outer = new("Outer", CompoundTypeKind.Class);
        CompoundTypeBlueprint inner = new("Inner", CompoundTypeKind.Class);
        ConstructorBlueprint outerConstructor = new("Outer", outer.Id, new NamedTypeReference("void"));
        ConstructorBlueprint innerConstructor = new("Inner", inner.Id, new NamedTypeReference("void"));
        outer.AddConstructor(outerConstructor);
        inner.AddConstructor(innerConstructor);
        MethodBlueprint method = new("Main", program.Id, new NamedTypeReference("void"));

        ObjectCreationExpressionBlueprint outerCreation = new(
            new NamedTypeReference("Outer") { ResolvedType = outer })
        {
            Constructor = outerConstructor
        };
        outerCreation.AddArgument(new ObjectCreationExpressionBlueprint(
            new NamedTypeReference("Inner") { ResolvedType = inner })
        {
            Constructor = innerConstructor
        });
        LocalVariableBlueprint variable = new(
            "value", new NamedTypeReference("Outer") { ResolvedType = outer })
        {
            InitialValue = outerCreation
        };
        VariableDeclarationStatementBlueprint declaration = new();
        declaration.AddVariable(variable);
        method.Body = new BlockStatementBlueprint();
        method.Body.AddStatement(declaration);
        method.Body.AddStatement(new ExpressionStatementBlueprint
        {
            Expression = new ObjectCreationExpressionBlueprint(
                new NamedTypeReference("Inner") { ResolvedType = inner })
            {
                Constructor = innerConstructor
            }
        });
        program.AddMethod(method);
        file.AddDeclaration(program);
        file.AddDeclaration(outer);
        file.AddDeclaration(inner);

        DependencyGraph graph = GetFileNode(new DependencyGraphBuilder()
            .BuildDependencyAnalysis([file]), file).ChildGraph;

        Assert.Single(graph.Edges, edge =>
            ReferenceEquals(edge.From.Blueprint, variable) &&
            ReferenceEquals(edge.To.Blueprint, outerConstructor) &&
            edge.Type == DependencyEdgeType.Calls);
        Assert.Equal(2, graph.Edges.Count(edge =>
            ReferenceEquals(edge.From.Blueprint, method) &&
            ReferenceEquals(edge.To.Blueprint, innerConstructor) &&
            edge.Type == DependencyEdgeType.Calls));
        Assert.DoesNotContain(graph.Edges, edge =>
            ReferenceEquals(edge.From.Blueprint, variable) &&
            ReferenceEquals(edge.To.Blueprint, innerConstructor));
    }

    [Fact]
    public void BuildDependencyAnalysis_ResolvesLocalConstructorFromCSharpSource()
    {
        const string source = """
            class Vehicle
            {
                public Vehicle(string brand, string model, int year) { }
                public static void Main()
                {
                    Vehicle vehicle = new Vehicle("Volvo", "XC60", 2024);
                }
            }
            """;
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, source);
            FileBlueprint file = new ParsedResultTranslator().Translate(new CSharpParser(path).Parse());
            new PostProcessor().Process([file]);
            new ReferenceResolver().Resolve([file]);

            DependencyGraph graph = GetFileNode(new DependencyGraphBuilder()
                .BuildDependencyAnalysis([file]), file).ChildGraph;
            CompoundTypeBlueprint vehicle = Assert.IsType<CompoundTypeBlueprint>(
                Assert.Single(file.Declarations));
            ConstructorBlueprint constructor = Assert.Single(vehicle.Constructors);
            DependencyNode local = Assert.Single(Descendants(graph),
                node => node.Blueprint is LocalVariableBlueprint { Name: "vehicle" });

            Assert.Single(graph.Edges, edge =>
                ReferenceEquals(edge.From, local) &&
                ReferenceEquals(edge.To.Blueprint, vehicle) &&
                edge.Type == DependencyEdgeType.Uses);
            Assert.Single(graph.Edges, edge =>
                ReferenceEquals(edge.From, local) &&
                ReferenceEquals(edge.To.Blueprint, constructor) &&
                edge.Type == DependencyEdgeType.Calls);
        }
        finally
        {
            File.Delete(path);
        }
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

        DependencyGraph graph = GetFileNode(new DependencyGraphBuilder()
            .BuildDependencyAnalysis([file]), file).ChildGraph;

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

        DependencyGraph graph = GetFileNode(new DependencyGraphBuilder()
            .BuildDependencyAnalysis([file]), file).ChildGraph;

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

        CompositeDependencyNode implementationNode = GetFileNode(result, implementationFile);
        Assert.Same(implementationFile, implementationNode.Blueprint);
        Assert.Contains(
            implementationNode.ChildGraph.Nodes,
            node => ReferenceEquals(node.Blueprint, implementation));

        Assert.Contains(
            result.ProjectGraph.Edges,
            edge => ReferenceEquals(edge.From.Blueprint, implementation) &&
                    ReferenceEquals(edge.To.Blueprint, contract) &&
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
        DependencyGraph projectGraph = analysis.ProjectGraph.Graph;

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
                edge => ReferenceEquals(GetRoot(edge.From).Blueprint, from) &&
                        ReferenceEquals(GetRoot(edge.To).Blueprint, to) &&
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
        Assert.All(analysis.ProjectGraph.Nodes.OfType<CompositeDependencyNode>(), fileNode =>
            Assert.True(Descendants(fileNode.ChildGraph).Count() >= 5));
        Assert.Contains(
            analysis.ProjectGraph.Nodes.OfType<CompositeDependencyNode>()
                .SelectMany(fileNode => fileNode.ChildGraph.Edges),
            edge => edge.Scope == DependencyEdgeScope.Internal &&
                    ReferenceEquals(edge.From.Blueprint, reserve) &&
                    ReferenceEquals(edge.To.Blueprint, isAvailable));
        Assert.Contains(
            analysis.ProjectGraph.Nodes.OfType<CompositeDependencyNode>()
                .SelectMany(fileNode => fileNode.ChildGraph.Edges),
            edge => edge.Scope == DependencyEdgeScope.External &&
                    ReferenceEquals(edge.From.Blueprint, save) &&
                    ReferenceEquals(edge.To.Blueprint, audit));
        Assert.Contains(
            analysis.ProjectGraph.Edges,
            edge => ReferenceEquals(GetRoot(edge.From).Blueprint, serviceFile) &&
                    ReferenceEquals(GetRoot(edge.To).Blueprint, contractFile) &&
                    edge.Type == DependencyEdgeType.Calls &&
                    edge.Scope == DependencyEdgeScope.External);
        Assert.Contains(
            analysis.ProjectGraph.Edges,
            edge => ReferenceEquals(GetRoot(edge.From).Blueprint, serviceFile) &&
                    ReferenceEquals(GetRoot(edge.To).Blueprint, itemFile) &&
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

        DependencyGraph graph = GetFileNode(new DependencyGraphBuilder()
            .BuildDependencyAnalysis([file]), file).ChildGraph;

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

    private static CompositeDependencyNode GetFileNode(
        DependencyAnalysisResult result, FileBlueprint file) =>
        Assert.IsType<CompositeDependencyNode>(
            Assert.Single(result.ProjectGraph.Nodes, node => ReferenceEquals(node.Blueprint, file)));

    private static IEnumerable<DependencyNode> Descendants(DependencyGraph graph)
    {
        foreach (DependencyNode node in graph.Nodes)
        {
            yield return node;
            if (node is CompositeDependencyNode composite)
            {
                foreach (DependencyNode descendant in Descendants(composite.ChildGraph))
                {
                    yield return descendant;
                }
            }
        }
    }

    private static DependencyNode GetRoot(DependencyNode node)
    {
        while (node.Parent is not null)
        {
            node = node.Parent;
        }

        return node;
    }
}
