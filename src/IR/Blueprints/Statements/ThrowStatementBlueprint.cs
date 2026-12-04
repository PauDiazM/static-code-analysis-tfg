using IR.Expressions;

namespace IR.Statements;

public class ThrowStatementBlueprint : StatementBlueprint
{
    public ExpressionBlueprint? Expression { get; set; }
}
