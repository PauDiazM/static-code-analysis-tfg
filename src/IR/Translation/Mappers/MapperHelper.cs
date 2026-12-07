using IR.Blueprints;
using Parsers;
using IR.Blueprints.Location;
using IR.Blueprints.Organization;


namespace Translation.Helpers;

public static class MapperHelper
{
    public static void SetLocation<T>(T blueprint, ParsedElement element, FileBlueprint? file = null)
        where T : Blueprint
    {
        blueprint.Location = new SourceBlueprintLocation(
            file, 
            element.Location.Span, 
            element.Location.StartLine, 
            element.Location.StartColumn, 
            element.Location.EndLine, 
            element.Location.EndColumn);
    }
}