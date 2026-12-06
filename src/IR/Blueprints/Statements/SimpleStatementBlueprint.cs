namespace IR.Blueprints.Statements;

public enum SimpleStatementKind
{
    Break,
    Continue
}

public class SimpleStatementBlueprint : StatementBlueprint
{
    public SimpleStatementBlueprint(SimpleStatementKind kind)
    {
        Kind = kind;
    }

    public SimpleStatementKind Kind { get; }
}
