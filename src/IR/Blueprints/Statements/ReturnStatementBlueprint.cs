using IR.Expressions;

namespace IR.Statements;

public class ReturnStatementBlueprint : StatementBlueprint
{
    public ExpressionBlueprint? Expression { get; set; }
}
