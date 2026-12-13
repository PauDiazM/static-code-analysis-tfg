using Factories.Languages;
using Factories;
using IR.Blueprints.Organization;
using IR.Blueprints.Types;
using IR.Translation.PostProcessing;
using Parsers;
using Translation;
using Xunit;

namespace NamespaceUnification.Tests;

public class PostProcessorTests
{
    [Fact]
    public void QualifiedNamespaceName_IsPreservedAsOnePartialNamespace()
    {
        string tempFile = Path.Combine(
            Path.GetTempPath(),
            $"QualifiedNamespace-{Guid.NewGuid():N}.cs");
        File.WriteAllText(tempFile, "namespace IR.Blueprints;\n");

        try
        {
            ParseResult result = new ParserFactory()
                .Create(tempFile)
                .Parse();
            FileBlueprint file = new ParsedResultTranslator().Translate(result);

            PartialNamespaceBlueprint namespaceBlueprint =
                Assert.Single(file.Namespaces);
            Assert.Equal("IR.Blueprints", namespaceBlueprint.Name);
            Assert.Empty(namespaceBlueprint.Declarations);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public void QualifiedNamespaceNames_AreGroupedByFullName()
    {
        FileBlueprint firstFile = new("first.cs", Language.CSharp);
        FileBlueprint secondFile = new("second.cs", Language.CSharp);
        PartialNamespaceBlueprint first = new("A.B.C");
        PartialNamespaceBlueprint second = new("A.B.C");

        first.AddDeclaration(new CompoundTypeBlueprint(
            "First",
            CompoundTypeKind.Class));
        second.AddDeclaration(new CompoundTypeBlueprint(
            "Second",
            CompoundTypeKind.Class));
        firstFile.AddDeclaration(first);
        secondFile.AddDeclaration(second);

        new PostProcessor().Process([firstFile, secondFile]);

        UnifiedNamespaceBlueprint unified =
            Assert.Single(firstFile.Namespaces).UnifiedNamespace!;
        Assert.Equal("A.B.C", unified.Name);
        Assert.Equal(2, unified.PartialNamespaces.Count);
        Assert.Same(unified, secondFile.Namespaces.Single().UnifiedNamespace);
    }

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
