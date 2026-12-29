namespace IR.Blueprints.References;

public abstract class TypeReference
{
    public bool IsNullable { get; set; }

    public virtual string PrintType()
    {
        return $"{GetType().Name}{(IsNullable ? "?" : "")}";
    }
}
