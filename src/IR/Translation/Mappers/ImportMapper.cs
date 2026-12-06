using IR.Blueprints.Organization;
using Parsers;
using Translation.Helpers;
namespace Translation.Mappers;

public class ImportMapper
{
    public ImportBlueprint Map(ParsedElement element)
    {
        if (element is not ImportElement import)
        {
            throw new ArgumentException(
                "Expected an ImportElement.",
                nameof(element));
        }

        ImportBlueprint importBp = new ImportBlueprint(import.ImportedName)
        {
            Alias = import.Alias
        };

        MapperHelper.SetLocation(importBp, element);
        
        return importBp;
    }
}
