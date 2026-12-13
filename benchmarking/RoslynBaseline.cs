using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Benchmarking;

public static class RoslynBaseline
{
    public static void Export(
        string outputDirectory,
        IEnumerable<(string SourceFile, string RelativePath)> sourceFiles)
    {
        List<(string SourceFile, string RelativePath)> files = sourceFiles.ToList();

        MetadataReference[] references = ((string?)AppContext.GetData(
                "TRUSTED_PLATFORM_ASSEMBLIES"))
            ?.Split(Path.PathSeparator)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => MetadataReference.CreateFromFile(path))
            .ToArray() ?? [];

        CSharpParseOptions parseOptions = new(LanguageVersion.Preview);
        SyntaxTree[] syntaxTrees = files
            .Select(file => CSharpSyntaxTree.ParseText(
                File.ReadAllText(file.SourceFile),
                parseOptions,
                file.SourceFile))
            .ToArray();

        CSharpCompilation compilation = CSharpCompilation.Create(
            "RoslynBenchmarkBaseline",
            syntaxTrees,
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        foreach ((string sourceFile, string relativePath) in files)
        {
            SyntaxTree syntaxTree = syntaxTrees.First(tree =>
                Path.GetFullPath(tree.FilePath) == Path.GetFullPath(sourceFile));
            SemanticModel semanticModel = compilation.GetSemanticModel(syntaxTree);
            CompilationUnitSyntax root = (CompilationUnitSyntax)syntaxTree.GetRoot();

            string relativeDirectory = relativePath.EndsWith(
                ".cs",
                StringComparison.OrdinalIgnoreCase)
                ? relativePath[..^3]
                : relativePath;
            string resultDirectory = Path.Combine(
                outputDirectory,
                "roslyn",
                relativeDirectory);
            Directory.CreateDirectory(resultDirectory);

            List<string> nodes = [];
            HashSet<string> relationships = [];

            foreach (SyntaxNode node in root.DescendantNodesAndSelf())
            {
                FileLinePositionSpan span = node.GetLocation().GetLineSpan();
                ISymbol? declaredSymbol = semanticModel.GetDeclaredSymbol(node);
                SymbolInfo symbolInfo = semanticModel.GetSymbolInfo(node);
                ITypeSymbol? typeInfo = semanticModel.GetTypeInfo(node).Type;

                nodes.Add(string.Join(
                    ",",
                    Escape(node.Kind().ToString()),
                    Escape(node.GetType().Name),
                    Escape(node.ToString().Replace("\r", "\\r").Replace("\n", "\\n")),
                    Escape(sourceFile),
                    span.StartLinePosition.Line + 1,
                    span.StartLinePosition.Character + 1,
                    span.EndLinePosition.Line + 1,
                    span.EndLinePosition.Character + 1,
                    Escape(declaredSymbol?.ToDisplayString() ?? string.Empty),
                    Escape(symbolInfo.Symbol?.ToDisplayString() ?? string.Empty),
                    Escape(typeInfo?.ToDisplayString() ?? string.Empty),
                    Escape(string.Join(
                        "|",
                        symbolInfo.CandidateSymbols.Select(symbol =>
                            symbol.ToDisplayString())))));

                if (symbolInfo.Symbol is not null)
                {
                    ISymbol? containingSymbol =
                        FindContainingSymbol(node, semanticModel);
                    if (containingSymbol is not null)
                    {
                        relationships.Add(string.Join(
                            ",",
                            Escape(containingSymbol.ToDisplayString()),
                            "Resolved",
                            Escape(symbolInfo.Symbol.ToDisplayString()),
                            Escape(sourceFile)));
                    }
                }
            }

            File.WriteAllText(
                Path.Combine(resultDirectory, "blueprints.txt"),
                "syntax_kind,node_type,text,file,start_line,start_column,end_line,end_column,declared_symbol,resolved_symbol,type,candidate_symbols\n" +
                string.Join('\n', nodes) + '\n');

            File.WriteAllText(
                Path.Combine(resultDirectory, "relationships.md"),
                "# Semantic resolutions\n\n" +
                "```text\n" +
                string.Join('\n', relationships.Order()) +
                "\n```\n");

            List<string> diagnostics = syntaxTree.GetDiagnostics()
                .Concat(compilation.GetDiagnostics()
                    .Where(diagnostic => diagnostic.Location.SourceTree == syntaxTree))
                .DistinctBy(diagnostic => (
                    diagnostic.Id,
                    diagnostic.GetMessage(),
                    diagnostic.Location.SourceSpan.Start))
                .Select(diagnostic =>
                {
                    FileLinePositionSpan diagnosticSpan =
                        diagnostic.Location.GetLineSpan();
                    return string.Join(
                        ",",
                        diagnostic.Severity.ToString(),
                        diagnostic.Id,
                        diagnosticSpan.StartLinePosition.Line + 1,
                        diagnosticSpan.StartLinePosition.Character + 1,
                        Escape(diagnostic.GetMessage()));
                })
                .ToList();

            File.WriteAllText(
                Path.Combine(resultDirectory, "unsupported.txt"),
                "severity,id,line,column,message\n" +
                string.Join('\n', diagnostics) + '\n');
        }
    }

    private static ISymbol? FindContainingSymbol(
        SyntaxNode node,
        SemanticModel semanticModel)
    {
        foreach (SyntaxNode ancestor in node.AncestorsAndSelf())
        {
            ISymbol? symbol = semanticModel.GetDeclaredSymbol(ancestor);
            if (symbol is not null)
                return symbol;
        }

        return null;
    }

    private static string Escape(string value)
    {
        return value.Contains(',') ||
               value.Contains('"') ||
               value.Contains('\r') ||
               value.Contains('\n')
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;
    }
}
