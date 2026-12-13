using IR.Blueprints.Expressions;
using IR.Blueprints.Statements;
using IR.Blueprints.Variables;
using Parsers;
using Translation.Helpers;

namespace Translation.Mappers;

public class StatementMapper
{
    private readonly ExpressionMapper _expressionMapper;
    private readonly LocalVariableMapper _localVariableMapper;
    private readonly TypeReferenceMapper _typeReferenceMapper;
    private readonly Action<ParsedElement, string>? _reportUnsupported;

    public StatementMapper(
        ExpressionMapper expressionMapper,
        LocalVariableMapper localVariableMapper,
        TypeReferenceMapper typeReferenceMapper,
        Action<ParsedElement, string>? reportUnsupported = null)
    {
        _expressionMapper = expressionMapper
            ?? throw new ArgumentNullException(nameof(expressionMapper));
        _localVariableMapper = localVariableMapper
            ?? throw new ArgumentNullException(nameof(localVariableMapper));
        _typeReferenceMapper = typeReferenceMapper
            ?? throw new ArgumentNullException(nameof(typeReferenceMapper));
        _reportUnsupported = reportUnsupported;
    }

    public StatementBlueprint Map(ParsedElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        try
        {
            StatementBlueprint statement = element.Kind switch
            {
            ElementKind.Block => MapBlock(element),
            ElementKind.LocalDeclaration or ElementKind.VariableDeclaration
                => MapVariableDeclaration(element),
            ElementKind.ExpressionStatement => MapExpressionStatement(element),
            ElementKind.Return => MapReturn(element),
            ElementKind.Throw => MapThrow(element),
            ElementKind.Break => new SimpleStatementBlueprint(SimpleStatementKind.Break),
            ElementKind.Continue => new SimpleStatementBlueprint(SimpleStatementKind.Continue),
            ElementKind.Switch => MapSwitch(element),
            ElementKind.Try => MapTry(element),
            ElementKind.If => MapConditional(element),
            ElementKind.For or ElementKind.ForEach or ElementKind.While
                or ElementKind.DoWhile => MapLoop(element),
            ElementKind.GlobalStatement => MapGlobalStatement(element),
            _ => throw new NotSupportedException(
                $"No statement mapper is available for {element.Kind}.")
            };

            MapperHelper.SetLocation(statement, element);
            return statement;
        }
        catch (NotSupportedException exception) when (_reportUnsupported is not null)
        {
            _reportUnsupported(element, exception.Message);
            var unsupported = new UnsupportedStatementBlueprint(
                element is UnknownElement unknown ? unknown.NodeKind : element.Kind.ToString(),
                element.Text,
                exception.Message);
            MapperHelper.SetLocation(unsupported, element);
            return unsupported;
        }
        catch (Exception exception) when (exception is not ParsedElementTranslationException)
        {
            throw ParsedElementTranslationException.For(element, exception);
        }
    }

    public BlockStatementBlueprint MapExpressionBody(ParsedElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        ParsedElement? expression = element.Children
            .FirstOrDefault(child => ExpressionMapper.IsExpression(child));
        if (expression is null)
        {
            throw new ArgumentException(
                "An expression body must contain one expression.",
                nameof(element));
        }

        var block = new BlockStatementBlueprint();
        block.AddStatement(new ReturnStatementBlueprint
        {
            Expression = _expressionMapper.Map(expression)
        });
        MapperHelper.SetLocation(block, element);
        return block;
    }

    private BlockStatementBlueprint MapBlock(ParsedElement element)
    {
        var block = new BlockStatementBlueprint();
        foreach (ParsedElement child in element.Children)
        {
            if (child.Kind == ElementKind.Unknown && child is not UnknownElement { IsStatement: true })
            {
                foreach (ParsedElement descendant in GetSupportedStatements(child))
                {
                    block.AddStatement(Map(descendant));
                }
            }
            else
            {
                block.AddStatement(Map(child));
            }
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
            .SingleOrDefault(child => ExpressionMapper.IsExpression(child))
            ?? throw new ArgumentException(
                "An expression statement must contain one expression.",
                nameof(element));

        return new ExpressionStatementBlueprint
        {
            Expression = _expressionMapper.Map(expression)
        };
    }

    private StatementBlueprint MapGlobalStatement(ParsedElement element)
    {
        ParsedElement statement = GetSupportedStatements(element).FirstOrDefault()
            ?? throw new ArgumentException(
                "A global statement must contain a supported statement.",
                nameof(element));

        return Map(statement);
    }

    private ReturnStatementBlueprint MapReturn(ParsedElement element)
    {
        ParsedElement? expression = element.Children
            .SingleOrDefault(child => ExpressionMapper.IsExpression(child));

        return new ReturnStatementBlueprint
        {
            Expression = expression is null
                ? null
                : _expressionMapper.Map(expression)
        };
    }

    private ThrowStatementBlueprint MapThrow(ParsedElement element)
    {
        ParsedElement? expression = element.Children
            .SingleOrDefault(child => ExpressionMapper.IsExpression(child));
        return new ThrowStatementBlueprint
        {
            Expression = expression is null
                ? null
                : _expressionMapper.Map(expression)
        };
    }

    private SwitchStatementBlueprint MapSwitch(ParsedElement element)
    {
        ParsedElement expression = element.Children
            .FirstOrDefault(child => ExpressionMapper.IsExpression(child))
            ?? throw new ArgumentException(
                "A switch statement must contain an expression.",
                nameof(element));
        var switchStatement = new SwitchStatementBlueprint(
            _expressionMapper.Map(expression));

        foreach (ParsedElement child in element.Children
            .Where(child => child.Kind == ElementKind.SwitchSection))
        {
            var section = new SwitchSectionBlueprint
            {
                IsDefault = child.Text.Contains("default", StringComparison.Ordinal)
            };

            foreach (ParsedElement labelContainer in child.Children
                .Where(child => child.Kind == ElementKind.Unknown))
            {
                foreach (ParsedElement label in GetExpressionDescendants(labelContainer)
                    .Where(label => ExpressionMapper.IsExpression(label)))
                {
                    section.AddLabel(_expressionMapper.Map(label));
                }
            }

            foreach (ParsedElement statement in child.Children
                .Where(IsStatement))
            {
                section.AddStatement(Map(statement));
            }

            switchStatement.AddSection(section);
        }

        return switchStatement;
    }

    private TryStatementBlueprint MapTry(ParsedElement element)
    {
        ParsedElement bodyElement = element.Children
            .FirstOrDefault(child => child.Kind == ElementKind.Block)
            ?? throw new ArgumentException(
                "A try statement must contain a body.",
                nameof(element));
        var tryStatement = new TryStatementBlueprint(
            (BlockStatementBlueprint)Map(bodyElement));

        foreach (ParsedElement catchElement in element.Children
            .Where(child => child.Kind == ElementKind.Catch))
        {
            var catchClause = new CatchClauseBlueprint();
            ParsedElement? catchBody = catchElement.Children
                .FirstOrDefault(child => child.Kind == ElementKind.Block);
            if (catchBody is not null)
            {
                catchClause.Body =
                    (BlockStatementBlueprint)Map(catchBody);
            }

            ParsedElement? catchType = FindTypeElement(catchElement);
            if (catchType is not null)
            {
                catchClause.ExceptionType =
                    _typeReferenceMapper.Map(catchType);
            }

            ParsedElement? catchDeclaration = catchElement.Children
                .FirstOrDefault(child => child.Kind == ElementKind.Unknown);
            if (catchDeclaration is not null)
            {
                string[] declarationParts = catchDeclaration.Text
                    .Split([' ', '\t', '\r', '\n'],
                        StringSplitOptions.RemoveEmptyEntries);
                if (declarationParts.Length > 1)
                {
                    catchClause.VariableName =
                        declarationParts[^1].TrimEnd(')', ' ', '\t');
                }
            }

            tryStatement.AddCatch(catchClause);
        }

        ParsedElement? finallyElement = element.Children
            .FirstOrDefault(child => child.Kind == ElementKind.Finally);
        if (finallyElement is not null)
        {
            ParsedElement? finallyBody = finallyElement.Children
                .FirstOrDefault(child => child.Kind == ElementKind.Block);
            if (finallyBody is not null)
            {
                tryStatement.Finally =
                    (BlockStatementBlueprint)Map(finallyBody);
            }
        }

        return tryStatement;
    }

    private static bool IsSupportedStatementKind(ElementKind kind) =>
        kind is ElementKind.Block
            or ElementKind.LocalDeclaration
            or ElementKind.VariableDeclaration
            or ElementKind.ExpressionStatement
            or ElementKind.Return
            or ElementKind.Throw
            or ElementKind.Break
            or ElementKind.Continue
            or ElementKind.If
            or ElementKind.For
            or ElementKind.ForEach
            or ElementKind.While
            or ElementKind.DoWhile
            or ElementKind.Switch
            or ElementKind.Try;

    private static bool IsStatement(ParsedElement element) =>
        IsSupportedStatementKind(element.Kind)
        || element.Kind == ElementKind.Callable
        || element is UnknownElement { IsStatement: true };

    private static IEnumerable<ParsedElement> GetSupportedStatements(
        ParsedElement element)
    {
        if (IsStatement(element))
        {
            yield return element;
            yield break;
        }

        foreach (ParsedElement child in element.Children)
        {
            foreach (ParsedElement descendant in GetSupportedStatements(child))
            {
                yield return descendant;
            }
        }
    }

    private static IEnumerable<ParsedElement> GetExpressionDescendants(
        ParsedElement element)
    {
        foreach (ParsedElement child in element.Children)
        {
            yield return child;
            foreach (ParsedElement descendant in GetExpressionDescendants(child))
            {
                yield return descendant;
            }
        }
    }

    private static ParsedElement? FindTypeElement(ParsedElement element)
    {
        foreach (ParsedElement child in element.Children)
        {
            if (TypeReferenceMapper.IsType(child))
            {
                return child;
            }

            ParsedElement? descendant = FindTypeElement(child);
            if (descendant is not null)
            {
                return descendant;
            }
        }

        return null;
    }

    private static IEnumerable<ParsedElement> GetDescendants(
        ParsedElement element)
    {
        foreach (ParsedElement child in element.Children)
        {
            yield return child;
            foreach (ParsedElement descendant in GetDescendants(child))
            {
                yield return descendant;
            }
        }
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
            child => ExpressionMapper.IsExpression(child))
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
            if (ExpressionMapper.IsExpression(initialization))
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
