using Source;

namespace IR.Blueprints;

public abstract class Blueprint
{
    public Guid Id { get; } = Guid.NewGuid();

    public SourceLocation Location { get; set; } = new();
    
}