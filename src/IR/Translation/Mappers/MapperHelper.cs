using IR.Blueprints;
using Parsers;
using IR;


namespace Translation.Helpers;

public static class MapperHelper
{
    public static void SetLocation<T>(T blueprint, ParsedElement element)
        where T : Blueprint
    {
        blueprint.Location = element.Location;
    }
}