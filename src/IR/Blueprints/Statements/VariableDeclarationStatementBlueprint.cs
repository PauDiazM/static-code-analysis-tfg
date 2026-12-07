using IR.Blueprints.Variables;

namespace IR.Blueprints.Statements;

public class VariableDeclarationStatementBlueprint : StatementBlueprint
{
    private readonly List<LocalVariableBlueprint> _variables = [];

    public IReadOnlyList<LocalVariableBlueprint> Variables => _variables.AsReadOnly();

    public override IEnumerable<Blueprint> GetChildren()
    {
        foreach (LocalVariableBlueprint variable in _variables)
        {
            yield return variable;
        }
    }

    public void AddVariable(LocalVariableBlueprint variable)
    {
        ArgumentNullException.ThrowIfNull(variable);

        if (_variables.Any(existing => existing.Id == variable.Id))
        {
            throw new ArgumentException("The same variable cannot be added more than once.", nameof(variable));
        }

        _variables.Add(variable);
    }
}
