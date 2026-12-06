using IR.Blueprints;
namespace IR.Blueprints.Types;

public abstract class TypeBlueprint : NamedBlueprint
{
    protected TypeBlueprint(string name)
        : base(name)
    {
    }
}