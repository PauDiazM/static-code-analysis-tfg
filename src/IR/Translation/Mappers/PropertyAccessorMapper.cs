using IR.Blueprints.Members;
using Parsers;
using Translation.Helpers;
namespace Translation.Mappers;

public class PropertyAccessorMapper
{
    public PropertyAccessorBlueprint Map(ParsedElement element)
    {
        if (element is not AccessorElement accessor)
        {
            throw new ArgumentException(
                "Expected an AccessorElement.",
                nameof(element));
        }

        PropertyAccessorKind kind = accessor.Keyword switch
        {
            "get" => PropertyAccessorKind.Get,
            "set" => PropertyAccessorKind.Set,
            "init" => PropertyAccessorKind.Init,

            _ => throw new ArgumentOutOfRangeException(
                nameof(element),
                accessor.Keyword,
                "Unsupported property accessor.")
        };

        PropertyAccessorBlueprint propertyAccessorBp = new PropertyAccessorBlueprint(kind);

        foreach(var modifier in accessor.Modifiers)
        {
            propertyAccessorBp.AddModifier(modifier);
        }

        MapperHelper.SetLocation(propertyAccessorBp, element);
        
        return propertyAccessorBp;
    }
}