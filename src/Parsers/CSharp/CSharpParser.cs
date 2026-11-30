using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Source;

namespace Parsers.Roslyn;

public class CSharpParser(string filepath) : IParser
{
    public ParseResult Parse()
    {
        string source = File.ReadAllText(filepath);
        SyntaxTree syntaxTree = CSharpSyntaxTree.ParseText(source, path: filepath);
        ParsedElement root = new CSharpElementMapper().Map(syntaxTree.GetRoot());
        ParseResult result = new(root);

        foreach (Diagnostic diagnostic in syntaxTree.GetDiagnostics())
        {
            if (!diagnostic.Location.IsInSource)
                return null;

            FileLinePositionSpan lineSpan = diagnostic.Location.GetLineSpan();
            TextSpan span = diagnostic.Location.SourceSpan;

            SourceLocation location = new SourceLocation(
                new SourceSpan(span.Start, span.Length),
                lineSpan.StartLinePosition.Line + 1,
                lineSpan.StartLinePosition.Character + 1,
                lineSpan.EndLinePosition.Line + 1,
                lineSpan.EndLinePosition.Character + 1);


            result.Diagnostics.Add(new ParseDiagnostic(
                diagnostic.GetMessage(),
                diagnostic.Severity switch
                {
                    DiagnosticSeverity.Error => ParseDiagnosticSeverity.Error,
                    DiagnosticSeverity.Warning => ParseDiagnosticSeverity.Warning,
                    _ => ParseDiagnosticSeverity.Info
                },
                diagnostic.Id,
                location));
        }

        return result;
    }
}
