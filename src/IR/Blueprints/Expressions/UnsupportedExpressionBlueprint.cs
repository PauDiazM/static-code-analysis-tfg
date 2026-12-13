namespace IR.Blueprints.Expressions;

public sealed class UnsupportedExpressionBlueprint(
    string kind,
    string text,
    string reason) : ExpressionBlueprint
{
    public string Kind { get; } = kind;
    public string Text { get; } = text;
    public string Reason { get; } = reason;
}
