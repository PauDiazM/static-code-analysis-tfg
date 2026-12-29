using IR.Blueprints.Expressions;
using IR.Blueprints.References;

namespace IR.Blueprints.Variables;

public abstract class VariableBlueprint : NamedBlueprint
{
    protected VariableBlueprint(string name, TypeReference type)
        : base(name)
    {
        Type = type ?? throw new ArgumentNullException(nameof(type));
    }

    public TypeReference Type { get; }

    public ExpressionBlueprint? InitialValue { get; set; }

    public bool? IsMutable { get; set; }

    public VariableModifiers Modifiers { get; set; }

    public override IEnumerable<Blueprint> GetChildren()
    {
        if (InitialValue is not null)
        {
            yield return InitialValue;
        }
    }

    public override string PrintLabel()
    {
        return $"{Type.PrintType()} {Name}";
    }

    public void AddModifier(string modifier)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modifier);
        Modifiers |= modifier switch
        {
            "static" => VariableModifiers.Static,
            "const" => VariableModifiers.Const,
            "readonly" => VariableModifiers.ReadOnly,
            "volatile" => VariableModifiers.Volatile,
            "private" => VariableModifiers.Private,
            "protected" => VariableModifiers.Protected,
            "internal" => VariableModifiers.Internal,
            "public" => VariableModifiers.Public,
            "required" => VariableModifiers.Required,
            "new" => VariableModifiers.New,
            _ => VariableModifiers.None
        };
    }
}
