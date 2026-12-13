using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.MSBuild;
using Microsoft.CodeAnalysis.Text;
using Microsoft.Build.Locator;

namespace Benchmarking;

public static class RoslynBaseline
{
    public static async Task<RoslynProjectBaseline> LoadAsync(
        string projectPath,
        IEnumerable<(string SourceFile, string RelativePath)> sourceFiles)
    {
        List<(string SourceFile, string RelativePath)> files = sourceFiles.ToList();
        if (!MSBuildLocator.IsRegistered)
        {
            MSBuildLocator.RegisterDefaults();
        }

        using MSBuildWorkspace workspace = MSBuildWorkspace.Create();
        Project project = await workspace.OpenProjectAsync(Path.GetFullPath(projectPath));
        CSharpCompilation compilation = await project.GetCompilationAsync() as CSharpCompilation
            ?? throw new InvalidOperationException("The selected project is not a C# compilation.");
        foreach (WorkspaceDiagnostic diagnostic in workspace.Diagnostics)
        {
            Console.Error.WriteLine($"MSBuild workspace: {diagnostic.Message}");
        }
        if (workspace.Diagnostics.Any(diagnostic => diagnostic.Kind == WorkspaceDiagnosticKind.Failure))
        {
            throw new InvalidOperationException("Failed to load the project with MSBuild.");
        }

        Dictionary<string, SyntaxTree> syntaxTrees = compilation.SyntaxTrees
            .Where(tree => !string.IsNullOrWhiteSpace(tree.FilePath))
            .ToDictionary(tree => Path.GetFullPath(tree.FilePath), StringComparer.Ordinal);

        foreach ((string sourceFile, _) in files)
        {
            if (!syntaxTrees.ContainsKey(Path.GetFullPath(sourceFile)))
            {
                throw new InvalidOperationException(
                    $"Source file '{sourceFile}' is not included in project '{project.FilePath}'.");
            }
        }

        return new RoslynProjectBaseline(compilation, syntaxTrees, files);
    }
}

public sealed class RoslynProjectBaseline
{
    private readonly CSharpCompilation _compilation;
    private readonly IReadOnlyDictionary<string, SyntaxTree> _syntaxTrees;
    private readonly IReadOnlyList<(string SourceFile, string RelativePath)> _files;

    internal RoslynProjectBaseline(
        CSharpCompilation compilation,
        IReadOnlyDictionary<string, SyntaxTree> syntaxTrees,
        IReadOnlyList<(string SourceFile, string RelativePath)> files)
    {
        _compilation = compilation;
        _syntaxTrees = syntaxTrees;
        _files = files;
    }

    public void Export(string outputDirectory)
    {
        Diagnostic[] compilationDiagnostics = _compilation.GetDiagnostics().ToArray();
        HashSet<SyntaxTree> exportedTrees = _files
            .Select(file => _syntaxTrees[Path.GetFullPath(file.SourceFile)])
            .ToHashSet();
        string roslynDirectory = Path.Combine(outputDirectory, "roslyn");
        Directory.CreateDirectory(roslynDirectory);
        File.WriteAllText(
            Path.Combine(roslynDirectory, "project-diagnostics.txt"),
            string.Join('\n', compilationDiagnostics
                .Where(diagnostic => diagnostic.Location.SourceTree is null
                    || !exportedTrees.Contains(diagnostic.Location.SourceTree))
                .Select(diagnostic => diagnostic.ToString())));

        foreach ((string sourceFile, string relativePath) in _files)
        {
            SyntaxTree syntaxTree = _syntaxTrees[Path.GetFullPath(sourceFile)];
            SemanticModel semanticModel = _compilation.GetSemanticModel(syntaxTree);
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
                .Concat(compilationDiagnostics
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
