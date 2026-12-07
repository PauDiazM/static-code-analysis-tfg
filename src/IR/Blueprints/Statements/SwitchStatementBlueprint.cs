using IR.Blueprints.Expressions;

namespace IR.Blueprints.Statements;

public class SwitchSectionBlueprint
{
    private readonly List<ExpressionBlueprint> _labels = [];
    private readonly List<StatementBlueprint> _statements = [];

    public IReadOnlyList<ExpressionBlueprint> Labels => _labels;
    public IReadOnlyList<StatementBlueprint> Statements => _statements;
    public bool IsDefault { get; set; }

    public void AddLabel(ExpressionBlueprint label)
    {
        ArgumentNullException.ThrowIfNull(label);
        _labels.Add(label);
    }

    public void AddStatement(StatementBlueprint statement)
    {
        ArgumentNullException.ThrowIfNull(statement);
        _statements.Add(statement);
    }
}

public class SwitchStatementBlueprint : StatementBlueprint
{
    private readonly List<SwitchSectionBlueprint> _sections = [];

    public SwitchStatementBlueprint(ExpressionBlueprint expression)
    {
        Expression = expression ?? throw new ArgumentNullException(nameof(expression));
    }

    public ExpressionBlueprint Expression { get; }
    public IReadOnlyList<SwitchSectionBlueprint> Sections => _sections;

    public override IEnumerable<Blueprint> GetChildren()
    {
        var seen = new HashSet<Blueprint>(ReferenceEqualityComparer.Instance);

        if (seen.Add(Expression))
        {
            yield return Expression;
        }

        foreach (SwitchSectionBlueprint section in _sections)
        {
            foreach (ExpressionBlueprint label in section.Labels)
            {
                if (seen.Add(label))
                {
                    yield return label;
                }
            }

            foreach (StatementBlueprint statement in section.Statements)
            {
                if (seen.Add(statement))
                {
                    yield return statement;
                }
            }
        }
    }

    public void AddSection(SwitchSectionBlueprint section)
    {
        ArgumentNullException.ThrowIfNull(section);
        _sections.Add(section);
    }
}
