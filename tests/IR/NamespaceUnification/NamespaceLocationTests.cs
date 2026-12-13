using Factories.Languages;
using IR.Blueprints.Location;
using IR.Blueprints.Organization;
using Source;
using Xunit;

namespace NamespaceUnification.Tests;

public class NamespaceLocationTests
{
    [Fact]
    public void PartialNamespace_KeepsItsOwnLocation()
    {
        PartialNamespaceBlueprint partial = new("Company")
        {
            Location = new SourceBlueprintLocation(
                null,
                new SourceSpan(0, 10),
                1,
                1,
                1,
                10)
        };

        Assert.Equal("Company", partial.Name);
        Assert.Equal(1, partial.Location.StartLine);
    }

    [Fact]
    public void UnifiedNamespace_ContainsOnlyPartialNamespaces()
    {
        UnifiedNamespaceBlueprint unified = new("Company");
        PartialNamespaceBlueprint first = new("Company");
        PartialNamespaceBlueprint second = new("Company");

        unified.AddPartialNamespace(first);
        unified.AddPartialNamespace(second);

        Assert.Equal(2, unified.PartialNamespaces.Count);
        Assert.Same(unified, first.UnifiedNamespace);
        Assert.Same(unified, second.UnifiedNamespace);
    }

    [Fact]
    public void FileBlueprint_ContainsOnlyPartialNamespaces()
    {
        FileBlueprint file = new("Company.cs", Language.CSharp);
        file.AddDeclaration(new PartialNamespaceBlueprint("Company"));

        Assert.Single(file.Namespaces);
        Assert.All(file.Declarations, declaration =>
            Assert.IsType<PartialNamespaceBlueprint>(declaration));
    }
}
