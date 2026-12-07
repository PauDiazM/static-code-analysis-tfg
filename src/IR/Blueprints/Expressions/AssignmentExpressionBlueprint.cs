namespace IR.Blueprints.Expressions;

public class AssignmentExpressionBlueprint : ExpressionBlueprint
{
    public AssignmentExpressionBlueprint(AssignmentOperatorKind operatorKind) => OperatorKind = operatorKind;

    public ExpressionBlueprint? LeftOperand { get; set; }

    public AssignmentOperatorKind OperatorKind { get; }

    public ExpressionBlueprint? RightOperand { get; set; }

    public override IEnumerable<Blueprint> GetChildren()
    {
        if (LeftOperand is not null)
        {
            yield return LeftOperand;
        }

        if (RightOperand is not null && !ReferenceEquals(RightOperand, LeftOperand))
        {
            yield return RightOperand;
        }
    }
 
}
