namespace Parsers;

public class UnknownElement(ElementKind kind = ElementKind.Unknown) : ParsedElement(kind)
{
    public string Content { get; set; } = string.Empty;
    public string NodeKind {get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public bool IsExpression { get; set; }
    public bool IsStatement { get; set; }
    public bool IsMember { get; set; }
    public bool IsType { get; set; }
}