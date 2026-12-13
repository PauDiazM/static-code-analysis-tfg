using Factories.Languages;
using IR.Blueprints.Callables;
using IR.Blueprints.Expressions;
using IR.Blueprints.Members;
using IR.Blueprints.Organization;
using IR.Blueprints.References;
using IR.Blueprints.Statements;
using IR.Blueprints.Types;
using IR.Blueprints.Variables;
using IR.ReferenceResolution;
using IR.Translation.PostProcessing;
using Xunit;

namespace NamespaceUnification.Tests;

public class ReferenceResolverTests
{
    [Fact]
    public void Resolve_FillsImplementedInterfaceReferenceWithinNamespace()
    {
        FileBlueprint file = new("interfaces.cs", Language.CSharp);
        PartialNamespaceBlueprint namespaceBlueprint = new("Application");
        CompoundTypeBlueprint interfaceType = new(
            "IService",
            CompoundTypeKind.Interface);
        CompoundTypeBlueprint implementationType = new(
            "Service",
            CompoundTypeKind.Class);
        NamedTypeReference implementedInterface =
            new("IService");

        implementationType.AddImplementedInterface(implementedInterface);
        namespaceBlueprint.AddDeclaration(interfaceType);
        namespaceBlueprint.AddDeclaration(implementationType);
        file.AddDeclaration(namespaceBlueprint);

        PostProcessor postProcessor = new();
        postProcessor.Process([file]);
        new ReferenceResolver().Resolve([file]);

        Assert.Same(interfaceType, implementedInterface.ResolvedType);
    }

    [Fact]
    public void Resolve_FillsImplementedInterfaceReferenceAcrossFiles()
    {
        FileBlueprint interfaceFile = new("IService.cs", Language.CSharp);
        PartialNamespaceBlueprint interfaceNamespace = new("Application");
        CompoundTypeBlueprint interfaceType = new(
            "IService",
            CompoundTypeKind.Interface);
        interfaceNamespace.AddDeclaration(interfaceType);
        interfaceFile.AddDeclaration(interfaceNamespace);

        FileBlueprint implementationFile = new("Service.cs", Language.CSharp);
        PartialNamespaceBlueprint implementationNamespace = new("Application");
        CompoundTypeBlueprint implementationType = new(
            "Service",
            CompoundTypeKind.Class);
        NamedTypeReference implementedInterface = new("IService");
        implementationType.AddImplementedInterface(implementedInterface);
        implementationNamespace.AddDeclaration(implementationType);
        implementationFile.AddDeclaration(implementationNamespace);

        PostProcessor postProcessor = new();
        postProcessor.Process([interfaceFile, implementationFile]);
        new ReferenceResolver().Resolve([interfaceFile, implementationFile]);

        Assert.Same(interfaceType, implementedInterface.ResolvedType);
    }

    [Fact]
    public void Resolve_FillsImplementedInterfaceReferenceFromImportedNamespace()
    {
        FileBlueprint interfaceFile = new("IService.cs", Language.CSharp);
        PartialNamespaceBlueprint contractsNamespace = new("Contracts");
        CompoundTypeBlueprint interfaceType = new(
            "IService",
            CompoundTypeKind.Interface);
        contractsNamespace.AddDeclaration(interfaceType);
        interfaceFile.AddDeclaration(contractsNamespace);

        FileBlueprint implementationFile = new("Service.cs", Language.CSharp);
        implementationFile.AddImport(new ImportBlueprint("Contracts"));
        PartialNamespaceBlueprint applicationNamespace = new("Application");
        CompoundTypeBlueprint implementationType = new(
            "Service",
            CompoundTypeKind.Class);
        NamedTypeReference implementedInterface = new("IService");
        implementationType.AddImplementedInterface(implementedInterface);
        applicationNamespace.AddDeclaration(implementationType);
        implementationFile.AddDeclaration(applicationNamespace);

        PostProcessor postProcessor = new();
        postProcessor.Process([interfaceFile, implementationFile]);
        new ReferenceResolver().Resolve([interfaceFile, implementationFile]);

        Assert.Same(interfaceType, implementedInterface.ResolvedType);
    }

    [Fact]
    public void Resolve_ResolvesNamedTypesInsideArrayAndGenericReferences()
    {
        FileBlueprint file = new("GenericTypes.cs", Language.CSharp);
        PartialNamespaceBlueprint namespaceBlueprint = new("Application");
        CompoundTypeBlueprint widgetType = new(
            "Widget",
            CompoundTypeKind.Class);
        CompoundTypeBlueprint boxType = new(
            "Box",
            CompoundTypeKind.Class);
        CompoundTypeBlueprint ownerType = new(
            "Owner",
            CompoundTypeKind.Class);

        NamedTypeReference arrayElementType = new("Widget");
        ownerType.AddField(new FieldBlueprint(
            "Widgets",
            ownerType.Id,
            new ArrayTypeReference(arrayElementType)));

        NamedTypeReference genericTypeName = new("Box");
        NamedTypeReference genericArrayElementName = new("Widget");
        GenericTypeReference genericType = new(genericTypeName);
        genericType.TypeArguments.Add(
            new ArrayTypeReference(genericArrayElementName));
        ownerType.AddField(new FieldBlueprint(
            "WidgetBoxes",
            ownerType.Id,
            genericType));

        namespaceBlueprint.AddDeclaration(widgetType);
        namespaceBlueprint.AddDeclaration(boxType);
        namespaceBlueprint.AddDeclaration(ownerType);
        file.AddDeclaration(namespaceBlueprint);

        new PostProcessor().Process([file]);
        new ReferenceResolver().Resolve([file]);

        Assert.Same(widgetType, arrayElementType.ResolvedType);
        Assert.Same(boxType, genericTypeName.ResolvedType);
        Assert.Same(widgetType, genericArrayElementName.ResolvedType);
    }

    [Fact]
    public void Resolve_ResolvesQualifiedTypesInNestedNamespaces()
    {
        FileBlueprint file = new("QualifiedTypes.cs", Language.CSharp);

        PartialNamespaceBlueprint namespaceA = new("A");
        PartialNamespaceBlueprint modelsA = new("Models");
        CompoundTypeBlueprint widgetA = new(
            "Widget",
            CompoundTypeKind.Class);
        modelsA.AddDeclaration(widgetA);
        namespaceA.AddDeclaration(modelsA);

        PartialNamespaceBlueprint namespaceB = new("B");
        PartialNamespaceBlueprint modelsB = new("Models");
        CompoundTypeBlueprint widgetB = new(
            "Widget",
            CompoundTypeKind.Class);
        modelsB.AddDeclaration(widgetB);
        namespaceB.AddDeclaration(modelsB);

        PartialNamespaceBlueprint clientNamespace = new("Client");
        CompoundTypeBlueprint clientType = new(
            "Client",
            CompoundTypeKind.Class);
        NamedTypeReference typeFromA = new("A.Models.Widget");
        NamedTypeReference typeFromB = new("B.Models.Widget");
        clientType.AddField(new FieldBlueprint(
            "First",
            clientType.Id,
            typeFromA));
        clientType.AddField(new FieldBlueprint(
            "Second",
            clientType.Id,
            typeFromB));
        clientNamespace.AddDeclaration(clientType);

        file.AddDeclaration(namespaceA);
        file.AddDeclaration(namespaceB);
        file.AddDeclaration(clientNamespace);

        new PostProcessor().Process([file]);
        new ReferenceResolver().Resolve([file]);

        Assert.Same(widgetA, typeFromA.ResolvedType);
        Assert.Same(widgetB, typeFromB.ResolvedType);
    }

    [Fact]
    public void Resolve_BindsImportToNamespaceDeclaration()
    {
        FileBlueprint contractsFile = new("Contracts.cs", Language.CSharp);
        PartialNamespaceBlueprint contractsNamespace = new("Contracts");
        contractsFile.AddDeclaration(contractsNamespace);

        FileBlueprint implementationFile = new("Service.cs", Language.CSharp);
        ImportBlueprint import = new("Contracts");
        implementationFile.AddImport(import);

        PostProcessor postProcessor = new();
        postProcessor.Process([contractsFile, implementationFile]);
        new ReferenceResolver().Resolve([contractsFile, implementationFile]);

        PartialNamespaceBlueprint partial =
            Assert.Single(contractsFile.Namespaces);
        Assert.Same(partial.UnifiedNamespace, import.Declaration);
    }

    [Fact]
    public void Resolve_ResolvesCatchExceptionTypesInNamespaceAndImportedNamespace()
    {
        FileBlueprint contractsFile = new("ExternalExceptions.cs", Language.CSharp);
        PartialNamespaceBlueprint contractsNamespace = new("Contracts");
        CompoundTypeBlueprint importedExceptionType = new(
            "ExternalException",
            CompoundTypeKind.Class);
        contractsNamespace.AddDeclaration(importedExceptionType);
        contractsFile.AddDeclaration(contractsNamespace);

        FileBlueprint file = new("TryCatch.cs", Language.CSharp);
        file.AddImport(new ImportBlueprint("Contracts"));
        PartialNamespaceBlueprint applicationNamespace = new("Application");
        CompoundTypeBlueprint localExceptionType = new(
            "LocalException",
            CompoundTypeKind.Class);
        NamedTypeReference localExceptionReference =
            new("LocalException");
        NamedTypeReference importedExceptionReference =
            new("ExternalException");
        TryStatementBlueprint tryStatement = new(new BlockStatementBlueprint());
        tryStatement.AddCatch(new CatchClauseBlueprint
        {
            ExceptionType = localExceptionReference
        });
        tryStatement.AddCatch(new CatchClauseBlueprint
        {
            ExceptionType = importedExceptionReference
        });

        CompoundTypeBlueprint ownerType = new(
            "Owner",
            CompoundTypeKind.Class);
        BlockStatementBlueprint methodBody = new();
        methodBody.AddStatement(tryStatement);
        MethodBlueprint method = new(
            "Run",
            ownerType.Id,
            new NamedTypeReference("void"))
        {
            Body = methodBody
        };
        ownerType.AddMethod(method);
        applicationNamespace.AddDeclaration(localExceptionType);
        applicationNamespace.AddDeclaration(ownerType);
        file.AddDeclaration(applicationNamespace);

        new PostProcessor().Process([contractsFile, file]);
        new ReferenceResolver().Resolve([contractsFile, file]);

        Assert.Same(localExceptionType, localExceptionReference.ResolvedType);
        Assert.Same(importedExceptionType, importedExceptionReference.ResolvedType);
    }

    [Fact]
    public void Resolve_BindsIdentifierMemberInvocationAndConstructorExpressions()
    {
        FileBlueprint file = new("Expressions.cs", Language.CSharp);
        PartialNamespaceBlueprint namespaceBlueprint = new("Application");
        CompoundTypeBlueprint deviceType = new(
            "Device",
            CompoundTypeKind.Class);
        FieldBlueprint nameField = new(
            "Name",
            deviceType.Id,
            new NamedTypeReference("string"));
        deviceType.AddField(nameField);

        MethodBlueprint transformMethod = new(
            "Transform",
            deviceType.Id,
            new NamedTypeReference("Device"));
        deviceType.AddMethod(transformMethod);

        ConstructorBlueprint constructor = new(
            "Device",
            deviceType.Id,
            new NamedTypeReference("Device"));
        deviceType.AddConstructor(constructor);

        CompoundTypeBlueprint controllerType = new(
            "Controller",
            CompoundTypeKind.Class);
        MethodBlueprint runMethod = new(
            "Run",
            controllerType.Id,
            new NamedTypeReference("void"));
        ParameterBlueprint deviceParameter = new(
            "device",
            new NamedTypeReference("Device"));
        runMethod.AddParameter(deviceParameter);

        LocalVariableBlueprint localDevice = new(
            "localDevice",
            new NamedTypeReference("Device"));
        VariableDeclarationStatementBlueprint localDeclaration = new();
        localDeclaration.AddVariable(localDevice);

        IdentifierExpressionBlueprint localIdentifier =
            new("localDevice");
        IdentifierExpressionBlueprint memberReceiver = new("device");
        MemberAccessExpressionBlueprint memberAccess = new("Name")
        {
            ParentExpression = memberReceiver
        };
        MemberAccessExpressionBlueprint invocationTarget =
            new("Transform")
            {
                ParentExpression = new IdentifierExpressionBlueprint("device")
            };
        InvocationExpressionBlueprint invocation = new()
        {
            Target = invocationTarget
        };
        ObjectCreationExpressionBlueprint creation =
            new(new NamedTypeReference("Device"));

        BlockStatementBlueprint body = new();
        body.AddStatement(localDeclaration);
        body.AddStatement(new ExpressionStatementBlueprint
        {
            Expression = localIdentifier
        });
        body.AddStatement(new ExpressionStatementBlueprint
        {
            Expression = memberAccess
        });
        body.AddStatement(new ExpressionStatementBlueprint
        {
            Expression = invocation
        });
        body.AddStatement(new ExpressionStatementBlueprint
        {
            Expression = creation
        });
        runMethod.Body = body;
        controllerType.AddMethod(runMethod);

        namespaceBlueprint.AddDeclaration(deviceType);
        namespaceBlueprint.AddDeclaration(controllerType);
        file.AddDeclaration(namespaceBlueprint);

        new PostProcessor().Process([file]);
        new ReferenceResolver().Resolve([file]);

        Assert.Same(localDevice, localIdentifier.Declaration);
        Assert.Same(
            deviceParameter,
            ((IdentifierExpressionBlueprint)invocationTarget.ParentExpression!).Declaration);
        Assert.Same(nameField, memberAccess.Declaration);
        Assert.Same(transformMethod, invocation.Callable);
        Assert.Same(constructor, creation.Constructor);
    }

    [Fact]
    public void Resolve_BindsEarlierVariableInSameDeclarationStatement()
    {
        FileBlueprint file = new("Locals.cs", Language.CSharp);
        PartialNamespaceBlueprint namespaceBlueprint = new("Application");
        CompoundTypeBlueprint type = new(
            "Example",
            CompoundTypeKind.Class);
        MethodBlueprint method = new(
            "Run",
            type.Id,
            new NamedTypeReference("void"));

        LocalVariableBlueprint first = new(
            "first",
            new NamedTypeReference("int"));
        IdentifierExpressionBlueprint firstReference = new("first");
        LocalVariableBlueprint second = new(
            "second",
            new NamedTypeReference("int"))
        {
            InitialValue = firstReference
        };
        VariableDeclarationStatementBlueprint declaration = new();
        declaration.AddVariable(first);
        declaration.AddVariable(second);

        BlockStatementBlueprint body = new();
        body.AddStatement(declaration);
        method.Body = body;
        type.AddMethod(method);
        namespaceBlueprint.AddDeclaration(type);
        file.AddDeclaration(namespaceBlueprint);

        new PostProcessor().Process([file]);
        new ReferenceResolver().Resolve([file]);

        Assert.Same(first, firstReference.Declaration);
    }

    [Fact]
    public void Resolve_BindsLoopInitializationVariableInConditionAndBody()
    {
        FileBlueprint file = new("LoopLocals.cs", Language.CSharp);
        PartialNamespaceBlueprint namespaceBlueprint = new("Application");
        CompoundTypeBlueprint type = new(
            "Example",
            CompoundTypeKind.Class);
        MethodBlueprint method = new(
            "Run",
            type.Id,
            new NamedTypeReference("void"));

        LocalVariableBlueprint counter = new(
            "counter",
            new NamedTypeReference("int"));
        VariableDeclarationStatementBlueprint declaration = new();
        declaration.AddVariable(counter);

        IdentifierExpressionBlueprint condition = new("counter");
        IdentifierExpressionBlueprint bodyReference = new("counter");
        BlockStatementBlueprint loopBody = new();
        loopBody.AddStatement(new ExpressionStatementBlueprint
        {
            Expression = bodyReference
        });

        LoopStatementBlueprint loop = new()
        {
            Kind = LoopKind.For,
            Condition = condition,
            Body = loopBody
        };
        loop.AddInitialization(declaration);

        BlockStatementBlueprint body = new();
        body.AddStatement(loop);
        method.Body = body;
        type.AddMethod(method);
        namespaceBlueprint.AddDeclaration(type);
        file.AddDeclaration(namespaceBlueprint);

        new PostProcessor().Process([file]);
        new ReferenceResolver().Resolve([file]);

        Assert.Same(counter, condition.Declaration);
        Assert.Same(counter, bodyReference.Declaration);
    }

    [Fact]
    public void Resolve_FillsImplementedInterfaceReferenceFromParentNamespace()
    {
        FileBlueprint file = new("Service.cs", Language.CSharp);
        PartialNamespaceBlueprint applicationNamespace = new("Application");
        CompoundTypeBlueprint interfaceType = new(
            "IService",
            CompoundTypeKind.Interface);
        PartialNamespaceBlueprint servicesNamespace = new("Services");
        CompoundTypeBlueprint implementationType = new(
            "Service",
            CompoundTypeKind.Class);
        NamedTypeReference implementedInterface = new("IService");

        implementationType.AddImplementedInterface(implementedInterface);
        servicesNamespace.AddDeclaration(implementationType);
        applicationNamespace.AddDeclaration(interfaceType);
        applicationNamespace.AddDeclaration(servicesNamespace);
        file.AddDeclaration(applicationNamespace);

        PostProcessor postProcessor = new();
        postProcessor.Process([file]);
        new ReferenceResolver().Resolve([file]);

        Assert.Same(interfaceType, implementedInterface.ResolvedType);
    }

    [Fact]
    public void Resolve_LeavesUnresolvedReferenceWhenTypeDoesNotExist()
    {
        FileBlueprint file = new("Service.cs", Language.CSharp);
        PartialNamespaceBlueprint namespaceBlueprint = new("Application");
        CompoundTypeBlueprint implementationType = new(
            "Service",
            CompoundTypeKind.Class);
        NamedTypeReference implementedInterface = new("IMissing");
        implementationType.AddImplementedInterface(implementedInterface);
        namespaceBlueprint.AddDeclaration(implementationType);
        file.AddDeclaration(namespaceBlueprint);

        PostProcessor postProcessor = new();
        postProcessor.Process([file]);
        new ReferenceResolver().Resolve([file]);

        Assert.Null(implementedInterface.ResolvedType);
    }

    [Fact]
    public void Resolve_DoesNotResolveTypeFromDifferentNamespaceWithoutImport()
    {
        FileBlueprint interfaceFile = new("IService.cs", Language.CSharp);
        PartialNamespaceBlueprint contractsNamespace = new("Contracts");
        contractsNamespace.AddDeclaration(new CompoundTypeBlueprint(
            "IService",
            CompoundTypeKind.Interface));
        interfaceFile.AddDeclaration(contractsNamespace);

        FileBlueprint implementationFile = new("Service.cs", Language.CSharp);
        PartialNamespaceBlueprint applicationNamespace = new("Application");
        CompoundTypeBlueprint implementationType = new(
            "Service",
            CompoundTypeKind.Class);
        NamedTypeReference implementedInterface = new("IService");
        implementationType.AddImplementedInterface(implementedInterface);
        applicationNamespace.AddDeclaration(implementationType);
        implementationFile.AddDeclaration(applicationNamespace);

        PostProcessor postProcessor = new();
        postProcessor.Process([interfaceFile, implementationFile]);
        new ReferenceResolver().Resolve([interfaceFile, implementationFile]);

        Assert.Null(implementedInterface.ResolvedType);
    }

    [Fact]
    public void Resolve_BindsIdentifierToEarlierGlobalVariable()
    {
        FileBlueprint file = new("Globals.cs", Language.CSharp);

        LocalVariableBlueprint device = new(
            "device",
            new NamedTypeReference("Device"));
        VariableDeclarationStatementBlueprint declaration = new();
        declaration.AddVariable(device);

        IdentifierExpressionBlueprint reference = new("device");
        ExpressionStatementBlueprint usage = new()
        {
            Expression = reference
        };

        file.AddGlobalStatement(declaration);
        file.AddGlobalStatement(usage);

        new PostProcessor().Process([file]);
        new ReferenceResolver().Resolve([file]);

        Assert.Same(device, reference.Declaration);
    }
}
