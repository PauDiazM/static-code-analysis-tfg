namespace IR.Blueprints.Variables;

[Flags]
public enum VariableModifiers
{
    None = 0,
    Static = 1 << 0,
    Const = 1 << 1,
    ReadOnly = 1 << 2,
    Volatile = 1 << 3,
    Private = 1 << 4,
    Protected = 1 << 5,
    Internal = 1 << 6,
    Public = 1 << 7,
    Required = 1 << 8,
    New = 1 << 9,
}