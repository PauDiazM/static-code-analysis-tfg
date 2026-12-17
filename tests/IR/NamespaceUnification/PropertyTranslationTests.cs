using IR.Blueprints.Members;
using IR.Blueprints.Organization;
using IR.Blueprints.Types;
using Parsers.Roslyn;
using Translation;
using Xunit;

namespace NamespaceUnification.Tests;

public class PropertyTranslationTests
{
    [Fact]
    public void Translate_PreservesInitAccessorsAndDistinguishesSetters()
    {
        const string source = """
            class Example
            {
                public string Name { get; private init; }
                public int Count { get; set; }
                public string Secret { init; }
            }
            """;
        string path = Path.GetTempFileName();

        try
        {
            File.WriteAllText(path, source);
            FileBlueprint file = new ParsedResultTranslator().Translate(
                new CSharpParser(path).Parse());
            CompoundTypeBlueprint type = Assert.IsType<CompoundTypeBlueprint>(
                Assert.Single(file.Declarations));

            PropertyBlueprint name = Assert.Single(type.Properties, p => p.Name == "Name");
            Assert.Equal(PropertyAccessorKind.Get, Assert.IsType<PropertyAccessorBlueprint>(name.Getter).AccessorKind);
            PropertyAccessorBlueprint initializer = Assert.IsType<PropertyAccessorBlueprint>(name.Setter);
            Assert.Equal(PropertyAccessorKind.Init, initializer.AccessorKind);
            Assert.Equal("private", Assert.Single(initializer.Modifiers));
            Assert.Contains(initializer, name.GetChildren());
            Assert.Equal(3, initializer.Location.StartLine);

            PropertyBlueprint count = Assert.Single(type.Properties, p => p.Name == "Count");
            Assert.Equal(PropertyAccessorKind.Set, Assert.IsType<PropertyAccessorBlueprint>(count.Setter).AccessorKind);

            PropertyBlueprint secret = Assert.Single(type.Properties, p => p.Name == "Secret");
            Assert.Null(secret.Getter);
            Assert.Equal(PropertyAccessorKind.Init, Assert.IsType<PropertyAccessorBlueprint>(secret.Setter).AccessorKind);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
