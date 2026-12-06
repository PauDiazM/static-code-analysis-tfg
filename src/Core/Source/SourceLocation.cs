namespace Source;

public record SourceLocation
{
    public SourceLocation()
    {
        Span = new SourceSpan(0, 0);
        StartLine = 0;
        StartColumn = 0;
        EndLine = 0;
        EndColumn = 0;
    }
    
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