namespace IR.Blueprints.References;

public class ArrayTypeReference : TypeReference
{
    public ArrayTypeReference(TypeReference elementType, int rank = 1)
    {
        ElementType = elementType ?? throw new ArgumentNullException(nameof(elementType));
        Rank = rank > 0
            ? rank
            : throw new ArgumentOutOfRangeException(nameof(rank));
    }

    public TypeReference ElementType { get; }

    public int Rank { get; }

    public override string PrintType()
    {
        return $"{ElementType.PrintType()}[{new string(',', Rank - 1)}]{(IsNullable ? "?" : "")}";
    }
}
