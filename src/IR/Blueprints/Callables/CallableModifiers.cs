namespace IR.Blueprints.Callables;

[Flags]
public enum CallableModifiers
{
    None = 0,
    Static = 1 << 0,
    Abstract = 1 << 1,
    Virtual = 1 << 2,
    Override = 1 << 3,
    Private = 1 << 4,
    Protected = 1 << 5,
}
