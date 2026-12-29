namespace IR.Blueprints;

public abstract class NamedBlueprint : Blueprint
{
    protected NamedBlueprint(string name)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
    }

    public string Name { get; }

    public override string PrintLabel()
    {
        return $"{GetType().Name}: {Name}";
    }
}
