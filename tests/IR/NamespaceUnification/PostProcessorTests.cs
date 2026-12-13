using Factories.Languages;
using IR.Blueprints.Organization;
using IR.Blueprints.Types;
using IR.Translation.PostProcessing;
using Xunit;

namespace NamespaceUnification.Tests;

public class PostProcessorTests
{
    [Fact]
    public void Process_UnifiesPartialNamespacesAcrossFiles()
    {
        FileBlueprint firstFile = new("first.cs", Language.CSharp);
        FileBlueprint secondFile = new("second.cs", Language.CSharp);

        PartialNamespaceBlueprint first = new("Company");
        PartialNamespaceBlueprint second = new("Company");
        CompoundTypeBlueprint firstType = new("First", CompoundTypeKind.Class);
        CompoundTypeBlueprint secondType = new("Second", CompoundTypeKind.Class);
        first.AddDeclaration(firstType);
        second.AddDeclaration(secondType);
        firstFile.AddDeclaration(first);
        secondFile.AddDeclaration(second);

        new PostProcessor().Process([firstFile, secondFile]);

        UnifiedNamespaceBlueprint unified =
            Assert.Single(firstFile.Namespaces)
                .UnifiedNamespace!;
        Assert.Same(
            unified,
            Assert.Single(secondFile.Namespaces).UnifiedNamespace);
        Assert.Collection(
            unified.PartialNamespaces,
            partial => Assert.Same(first, partial),
            partial => Assert.Same(second, partial));
        Assert.Same(unified, first.UnifiedNamespace);
        Assert.Same(unified, second.UnifiedNamespace);
    }

    [Fact]
    public void Process_UnifiesNestedPartialNamespaces()
    {
        FileBlueprint firstFile = new("first.cs", Language.CSharp);
        FileBlueprint secondFile = new("second.cs", Language.CSharp);

        PartialNamespaceBlueprint firstRoot = new("Company");
        PartialNamespaceBlueprint firstNested = new("Products");
        firstRoot.AddDeclaration(firstNested);
        firstNested.AddDeclaration(
            new CompoundTypeBlueprint("First", CompoundTypeKind.Class));

        PartialNamespaceBlueprint secondRoot = new("Company");
        PartialNamespaceBlueprint secondNested = new("Products");
        secondRoot.AddDeclaration(secondNested);
        secondNested.AddDeclaration(
            new CompoundTypeBlueprint("Second", CompoundTypeKind.Class));

        firstFile.AddDeclaration(firstRoot);
        secondFile.AddDeclaration(secondRoot);

        new PostProcessor().Process([firstFile, secondFile]);

        UnifiedNamespaceBlueprint unified =
            Assert.Single(firstFile.Namespaces)
                .UnifiedNamespace!;
        Assert.Equal("Company", unified.Name);
        Assert.All(
            unified.PartialNamespaces,
            partial =>
            {
                PartialNamespaceBlueprint nested =
                    Assert.Single(partial.Declarations.OfType<PartialNamespaceBlueprint>());
                Assert.Equal("Products", nested.Name);
                Assert.Equal("Products", nested.UnifiedNamespace!.Name);
            });
    }
}
