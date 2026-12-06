using IR.Blueprints.Variables;
using Parsers;
using Translation.Helpers;

namespace Translation.Mappers;

public class ParameterMapper
{
    private readonly TypeReferenceMapper _typeReferenceMapper;

    public ParameterMapper(TypeReferenceMapper typeReferenceMapper)
    {
        _typeReferenceMapper = typeReferenceMapper
            ?? throw new ArgumentNullException(nameof(typeReferenceMapper));
    }

    public ParameterBlueprint Map(ParsedElement element)
    {
        if (element is not ParameterElement parameter)
        {
            throw new ArgumentException(
                "Expected a ParameterElement.",
                nameof(element));
        }

        var blueprint = new ParameterBlueprint(
            parameter.Name,
            _typeReferenceMapper.Map(
                TypeReferenceMapper.FindTypeElement(parameter),
                parameter.IsNullable));

        foreach (string modifier in parameter.Modifiers)
        {
            blueprint.AddPassingModifier(modifier);
        }

        MapperHelper.SetLocation(blueprint, element);
        return blueprint;
    }
}
