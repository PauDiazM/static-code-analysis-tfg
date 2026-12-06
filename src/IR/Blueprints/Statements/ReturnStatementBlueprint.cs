using IR.Blueprints.Expressions;

namespace IR.Blueprints.Statements;

public class ReturnStatementBlueprint : StatementBlueprint
{
    public ExpressionBlueprint? Expression { get; set; }
}
