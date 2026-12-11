namespace Parsers;

public class UnknownElement(ElementKind kind = ElementKind.Unknown) : ParsedElement(kind)
{
    public string Content { get; set; } = string.Empty;
    public string NodeKind {get; set; } = string.Empty;
}