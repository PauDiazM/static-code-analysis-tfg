using IR.Blueprints.Expressions;

namespace IR.Blueprints.Statements;

public class ExpressionStatementBlueprint : StatementBlueprint
{
    public ExpressionBlueprint? Expression { get; set; }

    public override IEnumerable<Blueprint> GetChildren()
    {
        if (Expression is not null)
        {
            yield return Expression;
        }
    }

}
