using IR.Expressions;
using IR.Statements;
using IR.Variables;
using Parsers;
using Translation.Helpers;

namespace Translation.Mappers;

public class StatementMapper
{
    private readonly ExpressionMapper _expressionMapper;
    private readonly LocalVariableMapper _localVariableMapper;
    private readonly TypeReferenceMapper _typeReferenceMapper;

    public StatementMapper(
        ExpressionMapper expressionMapper,
        LocalVariableMapper localVariableMapper,
        TypeReferenceMapper typeReferenceMapper)
    {
        _expressionMapper = expressionMapper
            ?? throw new ArgumentNullException(nameof(expressionMapper));
        _localVariableMapper = localVariableMapper
            ?? throw new ArgumentNullException(nameof(localVariableMapper));
        _typeReferenceMapper = typeReferenceMapper
            ?? throw new ArgumentNullException(nameof(typeReferenceMapper));
    }

    public StatementBlueprint Map(ParsedElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        StatementBlueprint statement = element.Kind switch
        {
            ElementKind.Block => MapBlock(element),
            ElementKind.LocalDeclaration or ElementKind.VariableDeclaration
                => MapVariableDeclaration(element),
            ElementKind.ExpressionStatement => MapExpressionStatement(element),
            ElementKind.Return => MapReturn(element),
            ElementKind.If => MapConditional(element),
            ElementKind.For or ElementKind.ForEach or ElementKind.While
                or ElementKind.DoWhile => MapLoop(element),
            _ => throw new NotSupportedException(
                $"No statement mapper is available for {element.Kind}.")
        };

        MapperHelper.SetLocation(statement, element);
        return statement;
    }

    private BlockStatementBlueprint MapBlock(ParsedElement element)
    {
        var block = new BlockStatementBlueprint();
        foreach (ParsedElement child in element.Children)
        {
            block.AddStatement(Map(child));
        }

        return block;
    }

    private VariableDeclarationStatementBlueprint MapVariableDeclaration(
        ParsedElement element)
    {
        ParsedElement declaration = element.Kind == ElementKind.LocalDeclaration
            ? element.Children.SingleOrDefault(
                child => child.Kind == ElementKind.VariableDeclaration)
                ?? throw new ArgumentException(
                    "A local declaration must contain a variable declaration.",
                    nameof(element))
            : element;

        IEnumerable<string> modifiers = element is DeclarationElement localDeclaration
            ? localDeclaration.Modifiers
            : [];
        ParsedElement typeElement = TypeReferenceMapper.FindTypeElement(declaration);
        var statement = new VariableDeclarationStatementBlueprint();

        foreach (VariableElement variable in declaration.Children.OfType<VariableElement>())
        {
            LocalVariableBlueprint blueprint = _localVariableMapper.Map(
                variable,
                typeElement,
                modifiers);
            statement.AddVariable(blueprint);
        }

        if (statement.Variables.Count == 0)
        {
            throw new ArgumentException(
                "The variable declaration contains no variables.",
                nameof(element));
        }

        return statement;
    }

    private ExpressionStatementBlueprint MapExpressionStatement(
        ParsedElement element)
    {
        ParsedElement expression = element.Children
            .SingleOrDefault(child => ExpressionMapper.IsExpressionKind(child.Kind))
            ?? throw new ArgumentException(
                "An expression statement must contain one expression.",
                nameof(element));

        return new ExpressionStatementBlueprint
        {
            Expression = _expressionMapper.Map(expression)
        };
    }

    private ReturnStatementBlueprint MapReturn(ParsedElement element)
    {
        ParsedElement? expression = element.Children
            .SingleOrDefault(child => ExpressionMapper.IsExpressionKind(child.Kind));

        return new ReturnStatementBlueprint
        {
            Expression = expression is null
                ? null
                : _expressionMapper.Map(expression)
        };
    }

    private ConditionalStatementBlueprint MapConditional(ParsedElement element)
    {
        ParsedElement[] children = element.Children.ToArray();
        if (children.Length < 2)
        {
            throw new ArgumentException(
                "An if statement must contain a condition and a true branch.",
                nameof(element));
        }

        ParsedElement condition = children.FirstOrDefault(
            child => ExpressionMapper.IsExpressionKind(child.Kind))
            ?? throw new ArgumentException(
                "An if statement must contain a supported condition.",
                nameof(element));
        ParsedElement whenTrue = children.FirstOrDefault(
            child => !ReferenceEquals(child, condition)
                && child.Kind != ElementKind.Else)
            ?? throw new ArgumentException(
                "An if statement must contain a true branch.",
                nameof(element));
        ParsedElement? elseClause = children.FirstOrDefault(
            child => child.Kind == ElementKind.Else);

        var conditional = new ConditionalStatementBlueprint
        {
            Condition = _expressionMapper.Map(condition),
            WhenTrue = MapAsBlock(whenTrue)
        };

        if (elseClause is not null)
        {
            ParsedElement elseStatement = elseClause.Children.SingleOrDefault()
                ?? throw new ArgumentException(
                    "An else clause must contain a statement.",
                    nameof(element));
            conditional.WhenFalse = Map(elseStatement);
        }

        return conditional;
    }

    private LoopStatementBlueprint MapLoop(ParsedElement element)
    {
        if (element is not LoopElement loop)
        {
            throw new ArgumentException(
                "Expected a LoopElement.",
                nameof(element));
        }

        var statement = new LoopStatementBlueprint
        {
            Kind = loop.Kind switch
            {
                ElementKind.For => LoopKind.For,
                ElementKind.ForEach => LoopKind.ForEach,
                ElementKind.While => LoopKind.While,
                ElementKind.DoWhile => LoopKind.DoWhile,
                _ => LoopKind.Unknown
            }
        };

        foreach (ParsedElement initialization in loop.Initializations)
        {
            if (ExpressionMapper.IsExpressionKind(initialization.Kind))
            {
                statement.AddInitialization(new ExpressionStatementBlueprint
                {
                    Expression = _expressionMapper.Map(initialization)
                });
            }
            else
            {
                statement.AddInitialization(Map(initialization));
            }
        }

        if (loop.Condition is not null)
        {
            statement.Condition = _expressionMapper.Map(loop.Condition);
        }

        foreach (ParsedElement update in loop.Updates)
        {
            statement.AddUpdate(_expressionMapper.Map(update));
        }

        if (loop.Kind == ElementKind.ForEach)
        {
            if (loop.IterationVariableType is null
                || loop.IterationVariableName is null
                || loop.IterationSource is null)
            {
                throw new ArgumentException(
                    "A foreach loop must define its iteration variable and source.",
                    nameof(element));
            }

            statement.IterationVariable = new LocalVariableBlueprint(
                loop.IterationVariableName.Name,
                _typeReferenceMapper.Map(loop.IterationVariableType));
            MapperHelper.SetLocation(
                statement.IterationVariable,
                loop.IterationVariableName);
            statement.IterationSource = _expressionMapper.Map(loop.IterationSource);
        }

        if (loop.Body is null)
        {
            throw new ArgumentException(
                "A loop must contain a body.",
                nameof(element));
        }

        statement.Body = MapAsBlock(loop.Body);

        return statement;
    }

    private BlockStatementBlueprint MapAsBlock(ParsedElement element)
    {
        if (element.Kind == ElementKind.Block)
        {
            return (BlockStatementBlueprint)Map(element);
        }

        var block = new BlockStatementBlueprint();
        block.AddStatement(Map(element));
        MapperHelper.SetLocation(block, element);
        return block;
    }
}
