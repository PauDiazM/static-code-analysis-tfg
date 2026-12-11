using Factories.Languages;
using IR.Blueprints.Location;
using IR.Blueprints.Organization;
using Presentation;
using Source;
using Xunit;

namespace NamespaceUnification.Tests;

public class NamespaceLocationTests
{
    [Fact]
    public void GetLocation_AggregatesLocationsForFileAcrossNestedNamespaces()
    {
        FileBlueprint file = new("first.cs", Language.CSharp);
        FileBlueprint otherFile = new("second.cs", Language.CSharp);
        NamespaceBlueprint root = new("Company");
        NamespaceBlueprint nested = new("Products");

        root.AddSourceLocation(new SourceBlueprintLocation(
            file,
            new SourceSpan(20, 4),
            4,
            2,
            5,
            1));
        root.AddSourceLocation(new SourceBlueprintLocation(
            otherFile,
            new SourceSpan(1, 200),
            10,
            1,
            20,
            1));
        nested.AddSourceLocation(new SourceBlueprintLocation(
            file,
            new SourceSpan(5, 2),
            1,
            3,
            1,
            5));
        root.AddDeclaration(nested);

        SourceBlueprintLocation location =
            Assert.IsType<SourceBlueprintLocation>(root.GetLocation(file));

        Assert.Equal(new SourceSpan(5, 19), location.Span);
        Assert.Equal(1, location.StartLine);
        Assert.Equal(3, location.StartColumn);
        Assert.Equal(5, location.EndLine);
        Assert.Equal(1, location.EndColumn);
        Assert.Null(new NamespaceBlueprint("Empty").GetLocation(file));
    }

    [Fact]
    public void FilePrinter_UsesNamespaceLocationForTheCurrentFile()
    {
        FileBlueprint firstFile = new("first.cs", Language.CSharp);
        FileBlueprint secondFile = new("second.cs", Language.CSharp);
        NamespaceBlueprint sharedNamespace = new("Company");
        sharedNamespace.AddSourceLocation(new SourceBlueprintLocation(
            firstFile,
            new SourceSpan(10, 2),
            2,
            4,
            3,
            6));
        sharedNamespace.AddSourceLocation(new SourceBlueprintLocation(
            secondFile,
            new SourceSpan(50, 3),
            10,
            1,
            12,
            5));
        firstFile.AddDeclaration(sharedNamespace);
        secondFile.AddDeclaration(sharedNamespace);

        TextWriter originalOutput = Console.Out;
        using StringWriter firstOutput = new();
        using StringWriter secondOutput = new();

        try
        {
            Console.SetOut(firstOutput);
            new FileBlueprintConsolePrinter().Print(firstFile);
            Console.SetOut(secondOutput);
            new FileBlueprintConsolePrinter().Print(secondFile);
        }
        finally
        {
            Console.SetOut(originalOutput);
        }

        Assert.Contains(
            "Namespace: Company | Lines: [2...3) Columns: [4...6)",
            firstOutput.ToString());
        Assert.Contains(
            "Namespace: Company | Lines: [10...12) Columns: [1...5)",
            secondOutput.ToString());
    }
}
