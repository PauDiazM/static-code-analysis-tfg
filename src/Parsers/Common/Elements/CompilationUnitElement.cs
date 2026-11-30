using Factories.Languages;

namespace Parsers;

public class CompilationUnitElement() : ParsedElement(ElementKind.CompilationUnit)
{
    public string Filepath { get; set; } = String.Empty;

    public Language Language { get; set; }

}