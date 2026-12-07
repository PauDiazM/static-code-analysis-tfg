using Source;

namespace Parsers;

public class ParsedElement(ElementKind kind)
{
    public ElementKind Kind { get; } = kind;
    public SourceLocation Location { get; set; } = new();
    public string Text { get; set; } = string.Empty;
    public List<ParsedElement> Children { get; } = new();
}
