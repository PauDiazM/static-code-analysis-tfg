using IR.Blueprints.Expressions;

namespace IR.Blueprints.Statements;

public class ConditionalStatementBlueprint : StatementBlueprint
{
    public ExpressionBlueprint? Condition { get; set; }

    public BlockStatementBlueprint? WhenTrue { get; set; }

    public StatementBlueprint? WhenFalse { get; set; }

    public override IEnumerable<Blueprint> GetChildren()
    {
        if (Condition is not null)
        {
            yield return Condition;
        }

        if (WhenTrue is not null)
        {
            yield return WhenTrue;
        }

        if (WhenFalse is not null &&
            !ReferenceEquals(WhenFalse, Condition) &&
            !ReferenceEquals(WhenFalse, WhenTrue))
        {
            yield return WhenFalse;
        }
    }

}