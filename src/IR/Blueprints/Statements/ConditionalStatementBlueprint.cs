using IR.Blueprints.Expressions;

namespace IR.Blueprints.Statements;

public class ConditionalStatementBlueprint : StatementBlueprint
{
    public ExpressionBlueprint? Condition { get; set; }

    public BlockStatementBlueprint? WhenTrue { get; set; }

    public StatementBlueprint? WhenFalse { get; set; }

}