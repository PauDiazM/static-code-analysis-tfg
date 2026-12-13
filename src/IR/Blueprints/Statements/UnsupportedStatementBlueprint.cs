namespace IR.Blueprints.Statements;

public sealed class UnsupportedStatementBlueprint(
    string kind,
    string text,
    string reason) : StatementBlueprint
{
    public string Kind { get; } = kind;
    public string Text { get; } = text;
    public string Reason { get; } = reason;
}
