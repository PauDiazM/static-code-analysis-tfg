using IR.Blueprints.Expressions;

namespace IR.Blueprints.Statements;

public class ExpressionStatementBlueprint : StatementBlueprint
{
    public ExpressionBlueprint? Expression { get; set; }

}
