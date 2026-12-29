namespace IR.Blueprints.Organization;

public class ImportBlueprint : Blueprint
{
    public ImportBlueprint(string importedName)
    {
        ImportedName = importedName ?? throw new ArgumentNullException(nameof(importedName));
    }

    public string ImportedName { get; }

    public Blueprint? Declaration { get; set; }

    public string? Alias { get; set; }

    public bool IsGlobal { get; set; }

    public bool IsStatic { get; set; }

    public override string PrintLabel()
    {
        return Alias is not null ? $"{ImportedName} as {Alias}" : ImportedName;
    }
}