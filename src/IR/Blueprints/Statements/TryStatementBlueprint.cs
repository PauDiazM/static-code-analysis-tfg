using IR.Blueprints.References;

namespace IR.Blueprints.Statements;

public class CatchClauseBlueprint
{
    public TypeReference? ExceptionType { get; set; }
    public string? VariableName { get; set; }
    public BlockStatementBlueprint? Body { get; set; }
}

public class TryStatementBlueprint : StatementBlueprint
{
    private readonly List<CatchClauseBlueprint> _catches = [];

    public TryStatementBlueprint(BlockStatementBlueprint body)
    {
        Body = body ?? throw new ArgumentNullException(nameof(body));
    }

    public BlockStatementBlueprint Body { get; }
    public IReadOnlyList<CatchClauseBlueprint> Catches => _catches;
    public BlockStatementBlueprint? Finally { get; set; }

    public void AddCatch(CatchClauseBlueprint catchClause)
    {
        ArgumentNullException.ThrowIfNull(catchClause);
        _catches.Add(catchClause);
    }
}
