namespace IR.Blueprints.References;

public class GenericTypeReference : TypeReference
{
    public GenericTypeReference(TypeReference genericType)
    {
        GenericType = genericType ?? throw new ArgumentNullException(nameof(genericType));
    }

    public TypeReference GenericType { get; }

    public List<TypeReference> TypeArguments { get; } = [];

    public override string PrintType()
    {
        string arguments = TypeArguments.Count > 0
            ? $"<{string.Join(", ", TypeArguments.Select(argument => argument.PrintType()))}>"
            : "";
        return $"{GenericType.PrintType()}{arguments}{(IsNullable ? "?" : "")}";
    }
}
