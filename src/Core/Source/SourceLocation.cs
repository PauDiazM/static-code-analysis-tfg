namespace Source;

public sealed record SourceLocation
{
    public SourceLocation(
        SourceSpan span,
        int startLine,
        int startColumn,
        int endLine,
        int endColumn)
    {
        Span = span;
        StartLine = startLine;
        StartColumn = startColumn;
        EndLine = endLine;
        EndColumn = endColumn;
    }

    public SourceSpan Span { get; }

    public int StartLine { get; }
    public int StartColumn { get; }
    public int EndLine { get; }
    public int EndColumn { get; }
}