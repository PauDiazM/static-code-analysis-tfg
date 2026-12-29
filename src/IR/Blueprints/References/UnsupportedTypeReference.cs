namespace IR.Blueprints.References;

public sealed class UnsupportedTypeReference(string text, string reason) : TypeReference
{
    public string Text { get; } = text;
    public string Reason { get; } = reason;

    public override string PrintType()
    {
        return $"[unsupported: {Text}]{(IsNullable ? "?" : "")}";
    }
}
