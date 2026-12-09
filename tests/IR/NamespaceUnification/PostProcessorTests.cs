using Factories.Languages;
using IR.Blueprints.Location;
using IR.Blueprints.Organization;
using IR.Blueprints.Types;
using IR.Translation.PostProcessing;
using Source;
using Xunit;

namespace NamespaceUnification.Tests;

public class PostProcessorTests
{
    [Fact]
    public void Process_UnifiesNamespacesAcrossFilesAndPreservesDeclarationsAndLocations()
    {
        FileBlueprint firstFile = new("first.cs", Language.CSharp);
        FileBlueprint secondFile = new("second.cs", Language.CSharp);

        NamespaceBlueprint firstRoot = new("Company") { Location = CreateLocation(1) };
        NamespaceBlueprint firstNested = new("Products") { Location = CreateLocation(2) };
        SourceBlueprintLocation existingRootSourceLocation =
            new(firstFile, new SourceSpan(50, 5), 5, 1, 5, 6);
        firstRoot.AddSourceLocation(existingRootSourceLocation);
        CompoundTypeBlueprint firstType = CreateType("First", 10);
        CompoundTypeBlueprint firstNestedType = CreateType("NestedFirst", 20);
        firstNested.AddDeclaration(firstNestedType);
        firstRoot.AddDeclaration(firstType);
        firstRoot.AddDeclaration(firstNested);
        firstFile.AddDeclaration(firstRoot);
        firstFile.AddImport(new ImportBlueprint("System"));

        NamespaceBlueprint secondRoot = new("Company") { Location = CreateLocation(3) };
        NamespaceBlueprint secondNested = new("Products") { Location = CreateLocation(4) };
        CompoundTypeBlueprint secondType = CreateType("Second", 30);
        CompoundTypeBlueprint secondNestedType = CreateType("NestedSecond", 40);
        secondNested.AddDeclaration(secondNestedType);
        secondRoot.AddDeclaration(secondType);
        secondRoot.AddDeclaration(secondNested);
        secondFile.AddDeclaration(secondRoot);
        secondFile.AddImport(new ImportBlueprint("System.Collections"));

        new PostProcessor().Process([firstFile, secondFile]);

        NamespaceBlueprint unifiedRoot = Assert.Single(firstFile.Namespaces);
        Assert.Same(unifiedRoot, Assert.Single(secondFile.Namespaces));
        Assert.Equal("Company", unifiedRoot.Name);
        Assert.Same(firstRoot.Location, unifiedRoot.Location);
        Assert.Collection(
            unifiedRoot.Declarations.OfType<CompoundTypeBlueprint>().OrderBy(type => type.Name),
            type => Assert.Same(firstType, type),
            type => Assert.Same(secondType, type));

        NamespaceBlueprint unifiedNested =
            Assert.Single(unifiedRoot.Declarations.OfType<NamespaceBlueprint>());
        Assert.Equal("Products", unifiedNested.Name);
        Assert.Same(firstNested.Location, unifiedNested.Location);
        Assert.Collection(
            unifiedNested.Declarations.OfType<CompoundTypeBlueprint>().OrderBy(type => type.Name),
            type => Assert.Same(firstNestedType, type),
            type => Assert.Same(secondNestedType, type));

        AssertSourceLocation(unifiedRoot, firstFile, firstType.Location);
        AssertSourceLocation(unifiedRoot, secondFile, secondType.Location);
        AssertSourceLocation(unifiedRoot, firstFile, firstRoot.Location);
        AssertSourceLocation(unifiedRoot, secondFile, secondRoot.Location);
        Assert.Contains(existingRootSourceLocation, unifiedRoot.SourceLocations);
        AssertSourceLocation(unifiedNested, firstFile, firstNestedType.Location);
        AssertSourceLocation(unifiedNested, secondFile, secondNestedType.Location);
        AssertSourceLocation(unifiedNested, firstFile, firstNested.Location);
        AssertSourceLocation(unifiedNested, secondFile, secondNested.Location);

        Assert.Equal("System", Assert.Single(firstFile.Imports).ImportedName);
        Assert.Equal("System.Collections", Assert.Single(secondFile.Imports).ImportedName);
    }

    [Fact]
    public void Process_UnifiesDuplicateDeclarationsInOneFileAndPreservesOtherNamespaces()
    {
        FileBlueprint file = new("combined.cs", Language.CSharp);
        NamespaceBlueprint firstSameNamespace = new("Shared");
        NamespaceBlueprint secondSameNamespace = new("Shared");
        NamespaceBlueprint unrelatedNamespace = new("Other") { Location = CreateLocation(30) };
        CompoundTypeBlueprint firstType = CreateType("First", 10);
        CompoundTypeBlueprint secondType = CreateType("Second", 20);
        SourceBlueprintLocation existingSourceLocation =
            new(file, new SourceSpan(31, 2), 3, 1, 3, 3);
        unrelatedNamespace.AddSourceLocation(existingSourceLocation);

        firstSameNamespace.AddDeclaration(firstType);
        secondSameNamespace.AddDeclaration(secondType);
        file.AddDeclaration(firstSameNamespace);
        file.AddDeclaration(secondSameNamespace);
        file.AddDeclaration(unrelatedNamespace);

        new PostProcessor().Process([file]);

        Assert.Equal(2, file.Namespaces.Count());
        NamespaceBlueprint unifiedNamespace =
            Assert.Single(file.Namespaces, ns => ns.Name == "Shared");
        Assert.Collection(
            unifiedNamespace.Declarations.OfType<CompoundTypeBlueprint>().OrderBy(type => type.Name),
            type => Assert.Same(firstType, type),
            type => Assert.Same(secondType, type));
        NamespaceBlueprint retainedNamespace =
            Assert.Single(file.Namespaces, ns => ns.Name == "Other");
        Assert.Same(unrelatedNamespace, retainedNamespace);
        Assert.Same(unrelatedNamespace.Location, retainedNamespace.Location);
        Assert.Same(existingSourceLocation, Assert.Single(retainedNamespace.SourceLocations));
        AssertSourceLocation(unifiedNamespace, file, firstType.Location);
        AssertSourceLocation(unifiedNamespace, file, secondType.Location);
    }

    [Fact]
    public void Process_LeavesFilesWithoutNamespacesUnchanged()
    {
        FileBlueprint file = new("empty.cs", Language.CSharp);
        ImportBlueprint import = new("System");
        file.AddImport(import);

        new PostProcessor().Process([file]);

        Assert.Empty(file.Namespaces);
        Assert.Same(import, Assert.Single(file.Imports));
    }

    [Fact]
    public void Process_TracksSourceLocationsWhenNoNamespaceFusionIsNeeded()
    {
        FileBlueprint file = new("single.cs", Language.CSharp);
        NamespaceBlueprint root = new("Company");
        NamespaceBlueprint nested = new("Products");
        CompoundTypeBlueprint rootType = CreateType("RootType", 10);
        CompoundTypeBlueprint nestedType = CreateType("NestedType", 20);
        SourceBlueprintLocation existingSourceLocation =
            new(file, new SourceSpan(30, 5), 3, 1, 3, 6);
        root.AddSourceLocation(existingSourceLocation);
        root.AddDeclaration(rootType);
        nested.AddDeclaration(nestedType);
        root.AddDeclaration(nested);
        file.AddDeclaration(root);

        PostProcessor processor = new();
        processor.Process([file]);
        processor.Process([file]);

        Assert.Same(root, Assert.Single(file.Namespaces));
        Assert.Same(nested, Assert.Single(root.Declarations.OfType<NamespaceBlueprint>()));
        Assert.Contains(existingSourceLocation, root.SourceLocations);
        AssertSourceLocation(root, file, rootType.Location);
        AssertSourceLocation(nested, file, nestedType.Location);
    }

    [Fact]
    public void Process_UnifiesRepeatedNestedNamespacesUnderSingleRoot()
    {
        FileBlueprint file = new("nested.cs", Language.CSharp);
        NamespaceBlueprint root = new("Company") { Location = CreateLocation(1) };
        NamespaceBlueprint firstNested = new("Products");
        NamespaceBlueprint secondNested = new("Products");
        CompoundTypeBlueprint firstType = CreateType("First", 10);
        CompoundTypeBlueprint secondType = CreateType("Second", 20);
        root.AddDeclaration(firstNested);
        root.AddDeclaration(secondNested);
        firstNested.AddDeclaration(firstType);
        secondNested.AddDeclaration(secondType);
        file.AddDeclaration(root);

        new PostProcessor().Process([file]);

        NamespaceBlueprint processedRoot = Assert.Single(file.Namespaces);
        Assert.NotSame(root, processedRoot);
        Assert.Same(root.Location, processedRoot.Location);
        NamespaceBlueprint processedNested =
            Assert.Single(processedRoot.Declarations.OfType<NamespaceBlueprint>());
        Assert.Collection(
            processedNested.Declarations.OfType<CompoundTypeBlueprint>().OrderBy(type => type.Name),
            type => Assert.Same(firstType, type),
            type => Assert.Same(secondType, type));
        AssertSourceLocation(processedNested, file, firstType.Location);
        AssertSourceLocation(processedNested, file, secondType.Location);
    }

    private static CompoundTypeBlueprint CreateType(string name, int startOffset)
    {
        return new CompoundTypeBlueprint(name, CompoundTypeKind.Class)
        {
            Location = CreateLocation(startOffset)
        };
    }

    private static SourceBlueprintLocation CreateLocation(int startOffset)
    {
        return new SourceBlueprintLocation(
            null,
            new SourceSpan(startOffset, 5),
            startOffset,
            1,
            startOffset,
            6);
    }

    private static void AssertSourceLocation(
        NamespaceBlueprint containingNamespace,
        FileBlueprint sourceFile,
        SourceLocation expectedLocation)
    {
        SourceBlueprintLocation sourceLocation = Assert.Single(
            containingNamespace.SourceLocations,
            location => ReferenceEquals(location.File, sourceFile) &&
                        location.Span == expectedLocation.Span);

        Assert.Equal(expectedLocation.StartLine, sourceLocation.StartLine);
        Assert.Equal(expectedLocation.StartColumn, sourceLocation.StartColumn);
        Assert.Equal(expectedLocation.EndLine, sourceLocation.EndLine);
        Assert.Equal(expectedLocation.EndColumn, sourceLocation.EndColumn);
    }
}
