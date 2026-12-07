using IR;
using IR.Blueprints.Callables;
using IR.Blueprints.References;
using IR.Blueprints.Types;
using Parsers;
using Translation.Helpers;

namespace Translation.Mappers;

public class CallableMapper
{
    private readonly TypeReferenceMapper _typeReferenceMapper;
    private readonly ParameterMapper _parameterMapper;
    private readonly StatementMapper _statementMapper;

    public CallableMapper(
        TypeReferenceMapper typeReferenceMapper,
        ParameterMapper parameterMapper,
        StatementMapper statementMapper)
    {
        _typeReferenceMapper = typeReferenceMapper
            ?? throw new ArgumentNullException(nameof(typeReferenceMapper));
        _parameterMapper = parameterMapper
            ?? throw new ArgumentNullException(nameof(parameterMapper));
        _statementMapper = statementMapper
            ?? throw new ArgumentNullException(nameof(statementMapper));
    }

    public void Map(ParsedElement element, CompoundTypeBlueprint container)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(container);

        CallableElement callable = element as CallableElement
            ?? throw new ArgumentException(
                "Expected a CallableElement.",
                nameof(element));

        switch (element.Kind)
        {
            case ElementKind.Method:
            case ElementKind.Callable:
                container.AddMethod(MapMethod(callable, container));
                break;
            case ElementKind.Constructor:
                container.AddConstructor(MapConstructor(callable, container));
                break;
            case ElementKind.Destructor:
                container.AddDestructor(MapDestructor(callable, container));
                break;
            default:
                throw new NotSupportedException(
                    $"No callable mapper is available for {element.Kind}.");
        }
    }

    private MethodBlueprint MapMethod(
        CallableElement element,
        CompoundTypeBlueprint container)
    {
        var method = new MethodBlueprint(
            element.Name,
            container.Id,
            _typeReferenceMapper.Map(
                TypeReferenceMapper.FindTypeElement(element)));

        PopulateCallable(method, element);
        MapperHelper.SetLocation(method, element);
        return method;
    }

    private ConstructorBlueprint MapConstructor(
        CallableElement element,
        CompoundTypeBlueprint container)
    {
        var constructor = new ConstructorBlueprint(
            element.Name,
            container.Id,
            new NamedTypeReference(container.Name));

        PopulateCallable(constructor, element);
        MapperHelper.SetLocation(constructor, element);
        return constructor;
    }

    private DestructorBlueprint MapDestructor(
        CallableElement element,
        CompoundTypeBlueprint container)
    {
        var destructor = new DestructorBlueprint(
            element.Name,
            container.Id,
            new NamedTypeReference(container.Name));

        PopulateCallable(destructor, element);
        MapperHelper.SetLocation(destructor, element);
        return destructor;
    }

    private void PopulateCallable(CallableBlueprint blueprint, CallableElement element)
    {
        foreach (ParsedElement parameterList in element.Children.Where(
            child => child.Kind == ElementKind.ParameterList))
        {
            foreach (ParameterElement parameter in parameterList.Children.OfType<ParameterElement>())
            {
                blueprint.AddParameter(_parameterMapper.Map(parameter));
            }
        }

        blueprint.Modifiers = MapModifiers(element.Modifiers);

        ParsedElement? body = element.Children.FirstOrDefault(
            child => child.Kind == ElementKind.Block);
        if (body is not null)
        {
            blueprint.Body = _statementMapper.Map(body)
                as IR.Blueprints.Statements.BlockStatementBlueprint
                ?? throw new InvalidOperationException(
                    $"Callable body for '{element.Name}' was not mapped to a block.");
        }

        if (body is null)
        {
            ParsedElement? arrowExpression = element.Children
                .FirstOrDefault(child => child.Kind == ElementKind.ArrowExpression);
            if (arrowExpression is not null)
            {
                blueprint.Body =
                    _statementMapper.MapExpressionBody(arrowExpression);
            }
        }
    }

    private static CallableModifiers MapModifiers(IEnumerable<string> modifiers)
    {
        CallableModifiers result = CallableModifiers.None;
        foreach (string modifier in modifiers)
        {
            result |= modifier switch
            {
                "static" => CallableModifiers.Static,
                "abstract" => CallableModifiers.Abstract,
                "virtual" => CallableModifiers.Virtual,
                "override" => CallableModifiers.Override,
                "private" => CallableModifiers.Private,
                "protected" => CallableModifiers.Protected,
                _ => CallableModifiers.None
            };
        }

        return result;
    }
}
