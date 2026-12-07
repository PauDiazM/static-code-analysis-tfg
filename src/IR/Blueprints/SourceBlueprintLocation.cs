using IR.Blueprints.Organization;
using Source;

namespace IR.Blueprints.Location;

public sealed record SourceBlueprintLocation : SourceLocation
{
    public SourceBlueprintLocation()
    : base()
    {
    }

    public SourceBlueprintLocation(
        FileBlueprint? file,
        SourceSpan span,
        int startLine,
        int startColumn,
        int endLine,
        int endColumn)
        : base(span, startLine, startColumn, endLine, endColumn)
    {
        File = file;
    }
    public FileBlueprint? File { get; set; }
}