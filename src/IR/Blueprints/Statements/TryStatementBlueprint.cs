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

    public override IEnumerable<Blueprint> GetChildren()
    {
        var seen = new HashSet<Blueprint>(ReferenceEqualityComparer.Instance);

        if (seen.Add(Body))
        {
            yield return Body;
        }

        foreach (CatchClauseBlueprint catchClause in _catches)
        {
            if (catchClause.Body is not null && seen.Add(catchClause.Body))
            {
                yield return catchClause.Body;
            }
        }

        if (Finally is not null && seen.Add(Finally))
        {
            yield return Finally;
        }
    }

    public void AddCatch(CatchClauseBlueprint catchClause)
    {
        ArgumentNullException.ThrowIfNull(catchClause);
        _catches.Add(catchClause);
    }
}
