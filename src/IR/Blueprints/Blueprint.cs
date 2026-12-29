using IR.Blueprints.Location;

namespace IR.Blueprints;

public abstract class Blueprint
{
    public Guid Id { get; } = Guid.NewGuid();

    public SourceBlueprintLocation Location { get; set; } = new();

    public virtual IEnumerable<Blueprint> GetChildren()
    {
        return Enumerable.Empty<Blueprint>();
    }

    public Blueprint? Parent { get; set; }

    public virtual string PrintLabel()
    {
        return GetType().Name;
    }
    
}