using CodeAnalysis.DependencyAnalysis.Graph;
using IR;
using IR.Blueprints.Callables;
using IR.Blueprints.Expressions;
using IR.Blueprints.Organization;
using IR.Blueprints.References;
using IR.Blueprints.Statements;
using IR.Blueprints.Types;
using IR.ReferenceResolution;
using IR.Translation.PostProcessing;
using Parsers;
using Parsers.Roslyn;
using Translation;
using Translation.Mappers;
using Xunit;

namespace NamespaceUnification.Tests;

public class ExpressionTranslationTests
{
    [Fact]
    public void Translate_ThrowExpressionsPreserveOperandsInCoalesceAndConditional()
    {
        FileBlueprint file = Translate("""
            class Example
            {
                string Coalesce(string x) => x ?? throw new Exception("missing");
                string Conditional(bool flag, string x) => flag ? x : throw new Exception();
            }
            """);
        CompoundTypeBlueprint type = Assert.IsType<CompoundTypeBlueprint>(Assert.Single(file.Declarations));

        var coalesce = Assert.IsType<BinaryExpressionBlueprint>(GetReturnExpression(type.Methods[0]));
        var throwExpression = Assert.IsType<ThrowExpressionBlueprint>(coalesce.RightOperand);
        var creation = Assert.IsType<ObjectCreationExpressionBlueprint>(throwExpression.Exception);
        Assert.Equal("missing", Assert.IsType<LiteralExpressionBlueprint>(Assert.Single(creation.Arguments)).Value);
        Assert.Equal(3, throwExpression.Location.StartLine);
        Assert.Same(creation, Assert.Single(throwExpression.GetChildren()));

        var conditional = Assert.IsType<ConditionalExpressionBlueprint>(GetReturnExpression(type.Methods[1]));
        Assert.IsType<ThrowExpressionBlueprint>(conditional.WhenFalse);
    }

    [Fact]
    public void Translate_SwitchExpressionsPreserveArmsGuardsAndNestedExpressions()
    {
        FileBlueprint file = Translate("""
            class Example
            {
                bool Check(int x) => true;
                string Describe(int x)
                {
                    string result = x switch
                    {
                        0 => "zero",
                        > 0 when Check(x) => x switch { 1 => "one", _ => "many" },
                        _ => throw new Exception()
                    };
                    return result;
                }
            }
            """);
        CompoundTypeBlueprint type = Assert.IsType<CompoundTypeBlueprint>(Assert.Single(file.Declarations));
        MethodBlueprint method = Assert.Single(type.Methods, method => method.Name == "Describe");
        var declaration = Assert.IsType<VariableDeclarationStatementBlueprint>(method.Body!.Statements[0]);
        var switchExpression = Assert.IsType<SwitchExpressionBlueprint>(Assert.Single(declaration.Variables).InitialValue);
        var input = Assert.IsType<IdentifierExpressionBlueprint>(switchExpression.Expression);
        Assert.Equal("x", input.Identifier);
        Assert.Equal(3, switchExpression.Arms.Count);
        Assert.Equal("0", switchExpression.Arms[0].Pattern);
        Assert.Null(switchExpression.Arms[0].Guard);
        Assert.Equal("zero", Assert.IsType<LiteralExpressionBlueprint>(switchExpression.Arms[0].Value).Value);

        SwitchExpressionArmBlueprint guarded = switchExpression.Arms[1];
        Assert.Equal("> 0", guarded.Pattern);
        var guard = Assert.IsType<InvocationExpressionBlueprint>(guarded.Guard);
        Assert.Equal(2, Assert.IsType<SwitchExpressionBlueprint>(guarded.Value).Arms.Count);
        Assert.Equal(9, guarded.Location.StartLine);
        Assert.IsType<ThrowExpressionBlueprint>(switchExpression.Arms[2].Value);

        new PostProcessor().Process([file]);
        new ReferenceResolver().Resolve([file]);
        Assert.Same(method.Parameters[0], input.Declaration);
        Assert.Same(guarded, guard.Parent);
        Assert.Same(switchExpression, guarded.Parent);
        MethodBlueprint check = Assert.Single(type.Methods, m => m.Name == "Check");
        Assert.Same(check, guard.Callable);
        DependencyGraph graph = Assert.IsType<CompositeDependencyNode>(Assert.Single(
            new DependencyGraphBuilder().BuildDependencyAnalysis([file]).ProjectGraph.Nodes)).ChildGraph;
        Assert.Contains(graph.Edges, edge =>
            ReferenceEquals(edge.From.Blueprint, method)
            && ReferenceEquals(edge.To.Blueprint, check)
            && edge.Type == DependencyEdgeType.Calls);
    }

    [Fact]
    public void Translate_SwitchExpressionAsInvocationArgument()
    {
        FileBlueprint file = Translate("""
            class Example
            {
                string Format(string value) => value;
                string Describe(int x) => Format(x switch { 0 => "zero", _ => "other" });
            }
            """);
        CompoundTypeBlueprint type = Assert.IsType<CompoundTypeBlueprint>(Assert.Single(file.Declarations));
        MethodBlueprint method = Assert.Single(type.Methods, method => method.Name == "Describe");
        var invocation = Assert.IsType<InvocationExpressionBlueprint>(GetReturnExpression(method));
        var switchExpression = Assert.IsType<SwitchExpressionBlueprint>(Assert.Single(invocation.Arguments));

        Assert.Equal(new[] { "0", "_" }, switchExpression.Arms.Select(arm => arm.Pattern));
    }

    [Fact]
    public void Resolve_SupportedReferencesInSwitchPatterns()
    {
        FileBlueprint file = Translate("""
            enum Status { Ready, Waiting }
            class Item { public int Value { get; set; } }
            class Example
            {
                const int Limit = 5;
                int StatusCode(Status status) => status switch
                {
                    Status.Ready or Status.Waiting => 1,
                    _ => 0
                };
                int Classify(object value) => value switch
                {
                    Item { Value: >= Limit } => 1,
                    Item other => 2,
                    _ => 0
                };
            }
            """);
        var status = Assert.Single(file.Declarations.OfType<CompoundTypeBlueprint>(), type => type.Name == "Status");
        var item = Assert.Single(file.Declarations.OfType<CompoundTypeBlueprint>(), type => type.Name == "Item");
        var example = Assert.Single(file.Declarations.OfType<CompoundTypeBlueprint>(), type => type.Name == "Example");
        var statusCode = Assert.Single(example.Methods, method => method.Name == "StatusCode");
        var classify = Assert.Single(example.Methods, method => method.Name == "Classify");
        var statusSwitch = Assert.IsType<SwitchExpressionBlueprint>(GetReturnExpression(statusCode));
        var typeSwitch = Assert.IsType<SwitchExpressionBlueprint>(GetReturnExpression(classify));

        new PostProcessor().Process([file]);
        new ReferenceResolver().Resolve([file]);

        Assert.Equal(2, statusSwitch.Arms[0].PatternExpressions.Count);
        var statusReference = Assert.IsType<MemberAccessExpressionBlueprint>(
            statusSwitch.Arms[0].PatternExpressions[0]);
        Assert.Same(Assert.Single(status.Fields, field => field.Name == "Ready"), statusReference.Declaration);
        Assert.Same(status, Assert.IsType<IdentifierExpressionBlueprint>(statusReference.ParentExpression).Declaration);
        var otherStatusReference = Assert.IsType<MemberAccessExpressionBlueprint>(
            statusSwitch.Arms[0].PatternExpressions[1]);
        Assert.Same(Assert.Single(status.Fields, field => field.Name == "Waiting"), otherStatusReference.Declaration);
        Assert.Same(item, Assert.IsType<NamedTypeReference>(
            Assert.Single(typeSwitch.Arms[0].PatternTypes)).ResolvedType);
        var constantReference = Assert.IsType<IdentifierExpressionBlueprint>(
            Assert.Single(typeSwitch.Arms[0].PatternExpressions));
        Assert.Same(Assert.Single(example.Fields, field => field.Name == "Limit"), constantReference.Declaration);
        Assert.Same(item, Assert.IsType<NamedTypeReference>(
            Assert.Single(typeSwitch.Arms[1].PatternTypes)).ResolvedType);
        Assert.Empty(typeSwitch.Arms[1].PatternExpressions);

        DependencyGraph graph = Assert.IsType<CompositeDependencyNode>(Assert.Single(
            new DependencyGraphBuilder().BuildDependencyAnalysis([file]).ProjectGraph.Nodes)).ChildGraph;
        Assert.Contains(graph.Edges, edge =>
            ReferenceEquals(edge.From.Blueprint, classify)
            && ReferenceEquals(edge.To.Blueprint, item)
            && edge.Type == DependencyEdgeType.Uses);
        Assert.Contains(graph.Edges, edge =>
            ReferenceEquals(edge.From.Blueprint, statusCode)
            && ReferenceEquals(edge.To.Blueprint, statusReference.Declaration)
            && edge.Type == DependencyEdgeType.References);
    }

    [Fact]
    public void Parse_PatternReferencesPointToNodesInOriginalPatternTree()
    {
        ParseResult result = Parse("""
            class Example
            {
                int M(object value) => value switch { Item { Value: >= Limit } => 1, _ => 0 };
            }
            """);
        SwitchPatternElement pattern = Assert.Single(
            Descendants(result.Root).OfType<SwitchPatternElement>(),
            candidate => candidate.Text.StartsWith("Item", StringComparison.Ordinal));
        ParsedElement tree = Assert.Single(pattern.Children);
        Assert.Contains(Assert.Single(pattern.TypeReferences), Descendants(tree));
        Assert.Contains(Assert.Single(pattern.ExpressionReferences), Descendants(tree));
    }

    [Fact]
    public void Map_RejectsSwitchArmWithMalformedGuard()
    {
        ParsedElement input = new IdentifierElement { Name = "x" };
        ParsedElement arm = new(ElementKind.SwitchExpressionArm);
        arm.Children.Add(new ParsedElement(ElementKind.Unknown) { Text = "_" });
        arm.Children.Add(new ParsedElement(ElementKind.WhenClause));
        arm.Children.Add(new LiteralElement { Value = "result" });
        ParsedElement expression = new(ElementKind.SwitchExpression);
        expression.Children.Add(input);
        expression.Children.Add(arm);

        var mapper = new ExpressionMapper(new TypeReferenceMapper());
        var exception = Assert.Throws<ParsedElementTranslationException>(() => mapper.Map(expression));
        Assert.IsType<ArgumentException>(exception.InnerException);
    }

    [Fact]
    public void Translate_RecordsUnsupportedElementsAndContinuesWithinTheFile()
    {
        FileBlueprint file = Translate("""
            class Example
            {
                int this[int index] => index;
                void Take(object first, object second) { }
                object Run()
                {
                    Take(() => 1, typeof(int));
                    lock (this) { Take(null, null); }
                    int Local() => 1;
                    return new object();
                }
                int After() => 7;
            }
            """);

        var type = Assert.IsType<CompoundTypeBlueprint>(Assert.Single(file.Declarations));
        var run = Assert.Single(type.Methods, method => method.Name == "Run");
        Assert.Contains(type.Methods, method => method.Name == "After");
        var call = Assert.IsType<InvocationExpressionBlueprint>(
            Assert.IsType<ExpressionStatementBlueprint>(run.Body!.Statements[0]).Expression);
        Assert.Equal(2, call.Arguments.Count);
        Assert.All(call.Arguments, argument => Assert.IsType<UnsupportedExpressionBlueprint>(argument));
        Assert.IsType<UnsupportedStatementBlueprint>(run.Body.Statements[1]);
        Assert.IsType<UnsupportedStatementBlueprint>(run.Body.Statements[2]);
        Assert.IsType<ReturnStatementBlueprint>(run.Body.Statements[3]);
        Assert.Equal(5, file.UnsupportedElements.Count);
        Assert.Contains(file.UnsupportedElements, element =>
            element.Kind == ElementKind.Lambda && element.Location.StartLine == 7);
        Assert.Contains(file.UnsupportedElements, element => element.NodeKind == "TypeOfExpression");
        Assert.Contains(file.UnsupportedElements, element => element.NodeKind == "LockStatement");
        Assert.Contains(file.UnsupportedElements, element => element.Kind == ElementKind.Callable);
        Assert.Contains(file.UnsupportedElements, element => element.Kind == ElementKind.Indexer);
        Assert.All(file.UnsupportedElements, element => Assert.False(string.IsNullOrWhiteSpace(element.Reason)));

        new PostProcessor().Process([file]);
        new ReferenceResolver().Resolve([file]);
        var graph = Assert.IsType<CompositeDependencyNode>(Assert.Single(
            new DependencyGraphBuilder().BuildDependencyAnalysis([file]).ProjectGraph.Nodes)).ChildGraph;
        Assert.Contains(graph.Edges, edge =>
            ReferenceEquals(edge.From.Blueprint, run)
            && edge.Type == DependencyEdgeType.Calls);
    }

    [Fact]
    public void Translate_UnsupportedElementsAreIsolatedBetweenFiles()
    {
        var translator = new ParsedResultTranslator();
        FileBlueprint first = translator.Translate(Parse("class A { object M() => () => 1; }"));
        FileBlueprint second = translator.Translate(Parse("class B { int M() => 1; }"));

        Assert.Single(first.UnsupportedElements);
        Assert.Empty(second.UnsupportedElements);
    }

    [Fact]
    public void Translate_RecordsUnsupportedTypesAndOperatorsWithoutLosingDeclarations()
    {
        FileBlueprint file = Translate("""
            class Example
            {
                (int, int) Pair((string, string) value)
                {
                    List<(int, int)> pairs = new();
                    object item = value as object;
                    object other = new Example { Name = "x" };
                    return (1, 2);
                }
                int After() => 3;
            }
            """);

        var type = Assert.IsType<CompoundTypeBlueprint>(Assert.Single(file.Declarations));
        var pair = Assert.Single(type.Methods, method => method.Name == "Pair");
        Assert.Contains(type.Methods, method => method.Name == "After");
        Assert.IsType<UnsupportedTypeReference>(pair.ReturnType);
        Assert.IsType<UnsupportedTypeReference>(Assert.Single(pair.Parameters).Type);
        var declaration = Assert.IsType<VariableDeclarationStatementBlueprint>(pair.Body!.Statements[0]);
        var generic = Assert.IsType<GenericTypeReference>(Assert.Single(declaration.Variables).Type);
        Assert.IsType<UnsupportedTypeReference>(Assert.Single(generic.TypeArguments));
        var item = Assert.IsType<VariableDeclarationStatementBlueprint>(pair.Body.Statements[1]);
        Assert.IsType<UnsupportedExpressionBlueprint>(Assert.Single(item.Variables).InitialValue);
        var other = Assert.IsType<VariableDeclarationStatementBlueprint>(pair.Body.Statements[2]);
        Assert.IsType<UnsupportedExpressionBlueprint>(Assert.Single(other.Variables).InitialValue);
        Assert.IsType<UnsupportedExpressionBlueprint>(
            Assert.IsType<ReturnStatementBlueprint>(pair.Body.Statements[3]).Expression);
        Assert.Contains(file.UnsupportedElements, element => element.NodeKind == "TupleType");
        Assert.Contains(file.UnsupportedElements, element =>
            element.Kind == ElementKind.ObjectCreation && element.Reason.Contains("initializers"));
        Assert.Contains(file.UnsupportedElements, element =>
            element.Kind == ElementKind.BinaryExpression && element.Reason.Contains("'as'"));
    }

    [Fact]
    public void Translate_MalformedSupportedElementsStillReportErrors()
    {
        ParseResult result = Parse("class Example { int M() => 1 + 2; }");
        ParsedElement binary = Assert.Single(
            Descendants(result.Root), element => element.Kind == ElementKind.BinaryExpression);
        binary.Children.Clear();

        var exception = Assert.Throws<ParsedElementTranslationException>(
            () => new ParsedResultTranslator().Translate(result));
        Assert.IsType<ArgumentException>(exception.InnerException);
    }

    [Fact]
    public void Translate_UnsupportedExpressionsInSwitchArmsAndGuardsArePreserved()
    {
        FileBlueprint file = Translate("""
            class Example
            {
                object M(int value) => value switch
                {
                    1 when typeof(int) => typeof(string),
                    _ => 0
                };
            }
            """);

        var type = Assert.IsType<CompoundTypeBlueprint>(Assert.Single(file.Declarations));
        var expression = Assert.IsType<SwitchExpressionBlueprint>(
            GetReturnExpression(Assert.Single(type.Methods)));
        Assert.IsType<UnsupportedExpressionBlueprint>(expression.Arms[0].Guard);
        Assert.IsType<UnsupportedExpressionBlueprint>(expression.Arms[0].Value);
        Assert.Equal(2, file.UnsupportedElements.Count);
    }

    private static ExpressionBlueprint? GetReturnExpression(MethodBlueprint method)
    {
        var statement = Assert.IsType<ReturnStatementBlueprint>(Assert.Single(method.Body!.Statements));
        return statement.Expression;
    }

    private static IEnumerable<ParsedElement> Descendants(ParsedElement element)
    {
        yield return element;
        foreach (ParsedElement child in element.Children)
        {
            foreach (ParsedElement descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }

    private static FileBlueprint Translate(string source) =>
        new ParsedResultTranslator().Translate(Parse(source));

    private static ParseResult Parse(string source)
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, source);
            return new CSharpParser(path).Parse();
        }
        finally
        {
            File.Delete(path);
        }
    }
}
