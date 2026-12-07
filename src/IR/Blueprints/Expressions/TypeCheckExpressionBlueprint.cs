namespace IR.Blueprints.Expressions;

public class TypeCheckExpressionBlueprint : ExpressionBlueprint
{
    public TypeCheckExpressionBlueprint(
        ExpressionBlueprint operand,
        string pattern)
    {
        Operand = operand ?? throw new ArgumentNullException(nameof(operand));
        Pattern = pattern;
    }

    public ExpressionBlueprint Operand { get; }
    public string Pattern { get; }

    public override IEnumerable<Blueprint> GetChildren()
    {
        yield return Operand;
    }
}
