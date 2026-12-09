using Factories.Languages;
using IR.Blueprints.Organization;
using IR.Blueprints.References;
using IR.Blueprints.Types;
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
        NamespaceBlueprint namespaceBlueprint = new("Application");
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
        NamespaceBlueprint interfaceNamespace = new("Application");
        CompoundTypeBlueprint interfaceType = new(
            "IService",
            CompoundTypeKind.Interface);
        interfaceNamespace.AddDeclaration(interfaceType);
        interfaceFile.AddDeclaration(interfaceNamespace);

        FileBlueprint implementationFile = new("Service.cs", Language.CSharp);
        NamespaceBlueprint implementationNamespace = new("Application");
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
        NamespaceBlueprint contractsNamespace = new("Contracts");
        CompoundTypeBlueprint interfaceType = new(
            "IService",
            CompoundTypeKind.Interface);
        contractsNamespace.AddDeclaration(interfaceType);
        interfaceFile.AddDeclaration(contractsNamespace);

        FileBlueprint implementationFile = new("Service.cs", Language.CSharp);
        implementationFile.AddImport(new ImportBlueprint("Contracts"));
        NamespaceBlueprint applicationNamespace = new("Application");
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
    public void Resolve_BindsImportToNamespaceDeclaration()
    {
        FileBlueprint contractsFile = new("Contracts.cs", Language.CSharp);
        NamespaceBlueprint contractsNamespace = new("Contracts");
        contractsFile.AddDeclaration(contractsNamespace);

        FileBlueprint implementationFile = new("Service.cs", Language.CSharp);
        ImportBlueprint import = new("Contracts");
        implementationFile.AddImport(import);

        PostProcessor postProcessor = new();
        postProcessor.Process([contractsFile, implementationFile]);
        new ReferenceResolver().Resolve([contractsFile, implementationFile]);

        Assert.Same(contractsNamespace, import.Declaration);
    }

    [Fact]
    public void Resolve_FillsImplementedInterfaceReferenceFromParentNamespace()
    {
        FileBlueprint file = new("Service.cs", Language.CSharp);
        NamespaceBlueprint applicationNamespace = new("Application");
        CompoundTypeBlueprint interfaceType = new(
            "IService",
            CompoundTypeKind.Interface);
        NamespaceBlueprint servicesNamespace = new("Services");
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
        NamespaceBlueprint namespaceBlueprint = new("Application");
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
        NamespaceBlueprint contractsNamespace = new("Contracts");
        contractsNamespace.AddDeclaration(new CompoundTypeBlueprint(
            "IService",
            CompoundTypeKind.Interface));
        interfaceFile.AddDeclaration(contractsNamespace);

        FileBlueprint implementationFile = new("Service.cs", Language.CSharp);
        NamespaceBlueprint applicationNamespace = new("Application");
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
}
