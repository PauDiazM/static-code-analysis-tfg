using IR;
using IR.Blueprints.Expressions;
using IR.Blueprints.References;
using Parsers;
using Translation.Helpers;

namespace Translation.Mappers;

public class ExpressionMapper
{
    private readonly TypeReferenceMapper _typeReferenceMapper;
    private readonly Action<ParsedElement, string>? _reportUnsupported;

    public ExpressionMapper(
        TypeReferenceMapper typeReferenceMapper,
        Action<ParsedElement, string>? reportUnsupported = null)
    {
        _typeReferenceMapper = typeReferenceMapper
            ?? throw new ArgumentNullException(nameof(typeReferenceMapper));
        _reportUnsupported = reportUnsupported;
    }

    public ExpressionBlueprint Map(ParsedElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        try
        {
            ExpressionBlueprint blueprint = element.Kind switch
            {
            ElementKind.Identifier => MapIdentifier(element),
            ElementKind.PredefinedType => new IdentifierExpressionBlueprint(element.Text),
            ElementKind.GenericName => new IdentifierExpressionBlueprint(
                element is GenericNameElement genericName
                    ? genericName.BaseType
                    : element.Text),
            ElementKind.Literal => MapLiteral(element),
            ElementKind.MemberAccess => MapMemberAccess(element),
            ElementKind.Invocation => MapInvocation(element),
            ElementKind.Assignment => MapAssignment(element),
            ElementKind.BinaryExpression => MapBinary(element),
            ElementKind.PrefixUnaryExpression
                or ElementKind.PostfixUnaryExpression
                or ElementKind.UnaryExpression => MapUnary(element),
            ElementKind.ObjectCreation => MapObjectCreation(element),
            ElementKind.ImplicitObjectCreation => MapImplicitObjectCreation(element),
            ElementKind.ElementAccess => MapIndexer(element),
            ElementKind.Initializer => MapArrayInitializer(element),
            ElementKind.ArrayCreation or ElementKind.ImplicitArrayCreation
                => MapArrayCreation(element),
            ElementKind.CollectionExpression => MapArrayInitializer(element),
            ElementKind.ConditionalExpression => MapConditionalExpression(element),
            ElementKind.ThrowExpression => MapThrowExpression(element),
            ElementKind.SwitchExpression => MapSwitchExpression(element),
            ElementKind.Cast => MapCast(element),
            ElementKind.IsExpression => MapTypeCheck(element),
            ElementKind.Await => MapAwait(element),
            ElementKind.ConditionalAccess => MapConditionalAccess(element),
            ElementKind.InterpolatedString => MapInterpolatedString(element),
            ElementKind.ParenthesizedExpression
                or ElementKind.Argument
                or ElementKind.EqualsValue
                or ElementKind.ArrowExpression => MapWrappedExpression(element),
            _ => throw new NotSupportedException(
                $"No expression mapper is available for {element.Kind}.")
            };

            MapperHelper.SetLocation(blueprint, element);
            return blueprint;
        }
        catch (NotSupportedException exception) when (_reportUnsupported is not null)
        {
            _reportUnsupported(element, exception.Message);
            var unsupported = new UnsupportedExpressionBlueprint(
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

    public static bool IsExpression(ParsedElement element) =>
        IsExpressionKind(element.Kind) || element is UnknownElement { IsExpression: true };

    public static bool IsExpressionKind(ElementKind kind) =>
        kind is ElementKind.Identifier
            or ElementKind.GenericName
            or ElementKind.Literal
            or ElementKind.Invocation
            or ElementKind.MemberAccess
            or ElementKind.Assignment
            or ElementKind.BinaryExpression
            or ElementKind.PrefixUnaryExpression
            or ElementKind.PostfixUnaryExpression
            or ElementKind.UnaryExpression
            or ElementKind.ObjectCreation
            or ElementKind.ImplicitObjectCreation
            or ElementKind.ElementAccess
            or ElementKind.ParenthesizedExpression
            or ElementKind.ConditionalExpression
            or ElementKind.ThrowExpression
            or ElementKind.SwitchExpression
            or ElementKind.IsExpression
            or ElementKind.Cast
            or ElementKind.Await
            or ElementKind.ConditionalAccess
            or ElementKind.Lambda
            or ElementKind.AnonymousMethod
            or ElementKind.InterpolatedString
            or ElementKind.ArrayCreation
            or ElementKind.ImplicitArrayCreation
            or ElementKind.Initializer
            or ElementKind.CollectionExpression;

    private static IdentifierExpressionBlueprint MapIdentifier(ParsedElement element)
    {
        if (element is not IdentifierElement identifier)
        {
            throw new ArgumentException(
                "Expected an IdentifierElement.",
                nameof(element));
        }

        return new IdentifierExpressionBlueprint(identifier.Name);
    }

    private static LiteralExpressionBlueprint MapLiteral(ParsedElement element)
    {
        if (element is not LiteralElement literal)
        {
            throw new ArgumentException(
                "Expected a LiteralElement.",
                nameof(element));
        }

        return new LiteralExpressionBlueprint(literal.Value);
    }

    private MemberAccessExpressionBlueprint MapMemberAccess(ParsedElement element)
    {
        if (element.Children.Count < 2)
        {
            throw new ArgumentException(
                "A member access must contain a receiver and a member name.",
                nameof(element));
        }

        ParsedElement nameElement = element.Children[^1];
        string name = nameElement switch
        {
            IdentifierElement identifier => identifier.Name,
            GenericNameElement genericName => genericName.BaseType,
            _ => nameElement.Text
        };

        var memberAccess = new MemberAccessExpressionBlueprint(name)
        {
            ParentExpression = Map(element.Children[0])
        };

        return memberAccess;
    }

    private InvocationExpressionBlueprint MapInvocation(ParsedElement element)
    {
        ParsedElement? target = element.Children.FirstOrDefault(
            child => child.Kind != ElementKind.ArgumentList);

        if (target is null)
        {
            throw new ArgumentException(
                "An invocation must contain a target expression.",
                nameof(element));
        }

        if (target.Kind == ElementKind.Unknown && !IsExpression(target))
        {
            target = GetExpressionDescendants(target)
                .FirstOrDefault(child => IsExpression(child));
            if (target is null)
            {
                throw new ArgumentException(
                    "An invocation target must contain an expression.",
                    nameof(element));
            }
        }

        var invocation = new InvocationExpressionBlueprint
        {
            Target = Map(target)
        };

        ParsedElement? arguments = element.Children.FirstOrDefault(
            child => child.Kind == ElementKind.ArgumentList);
        if (arguments is not null)
        {
            foreach (ParsedElement argument in arguments.Children)
            {
                invocation.AddArgument(Map(argument));
            }
        }

        return invocation;
    }

    private AssignmentExpressionBlueprint MapAssignment(ParsedElement element)
    {
        OperatorElement operation = GetOperator(element);
        List<ParsedElement> operands = GetExpressionChildren(element);
        if (operands.Count != 2)
        {
            throw new ArgumentException(
                "An assignment must contain exactly two operands.",
                nameof(element));
        }

        var assignment = new AssignmentExpressionBlueprint(
            MapAssignmentOperator(operation.Operator))
        {
            LeftOperand = Map(operands[0]),
            RightOperand = Map(operands[1])
        };

        return assignment;
    }

    private BinaryExpressionBlueprint MapBinary(ParsedElement element)
    {
        OperatorElement operation = GetOperator(element);
        BinaryOperatorKind operatorKind = MapBinaryOperator(operation.Operator);
        List<ParsedElement> operands = GetExpressionChildren(element);
        if (operands.Count != 2)
        {
            throw new ArgumentException(
                "A binary expression must contain exactly two operands.",
                nameof(element));
        }

        return new BinaryExpressionBlueprint(
            operatorKind)
        {
            LeftOperand = Map(operands[0]),
            RightOperand = Map(operands[1])
        };
    }

    private UnaryExpressionBlueprint MapUnary(ParsedElement element)
    {
        OperatorElement operation = GetOperator(element);
        ParsedElement operand = GetExpressionChildren(element).SingleOrDefault()
            ?? throw new ArgumentException(
                "A unary expression must contain exactly one operand.",
                nameof(element));

        var unary = new UnaryExpressionBlueprint(
            MapUnaryOperator(operation.Operator, element.Kind));
        unary.SetOperand(Map(operand));
        return unary;
    }

    private ObjectCreationExpressionBlueprint MapObjectCreation(ParsedElement element)
    {
        ParsedElement? typeElement = element.Children.FirstOrDefault(
            child => child.Kind is not ElementKind.ArgumentList
                and not ElementKind.Initializer);
        if (typeElement is null)
        {
            throw new ArgumentException(
                "Object creation must contain a type.",
                nameof(element));
        }

        if (element.Children.Any(child => child.Kind == ElementKind.Initializer))
        {
            throw new NotSupportedException(
                "Object initializers are not represented in the IR.");
        }

        var creation = new ObjectCreationExpressionBlueprint(
            _typeReferenceMapper.Map(typeElement));

        ParsedElement? arguments = element.Children.FirstOrDefault(
            child => child.Kind == ElementKind.ArgumentList);
        if (arguments is not null)
        {
            foreach (ParsedElement argument in arguments.Children)
            {
                creation.AddArgument(Map(argument));
            }
        }

        return creation;
    }

    private IndexerExpressionBlueprint MapIndexer(ParsedElement element)
    {
        ParsedElement? target = element.Children.FirstOrDefault(
            child => child.Kind != ElementKind.ArgumentList);
        if (target is null)
        {
            throw new ArgumentException(
                "An element access must contain a target expression.",
                nameof(element));
        }

        var indexer = new IndexerExpressionBlueprint
        {
            Target = Map(target)
        };

        ParsedElement? arguments = element.Children.FirstOrDefault(
            child => child.Kind == ElementKind.ArgumentList);
        if (arguments is not null)
        {
            foreach (ParsedElement argument in arguments.Children)
            {
                indexer.AddIndex(Map(argument));
            }
        }

        return indexer;
    }

    private ConditionalExpressionBlueprint MapConditionalExpression(
        ParsedElement element)
    {
        ParsedElement[] expressions = element.Children
            .Where(child => IsExpression(child))
            .ToArray();
        if (expressions.Length != 3)
        {
            throw new ArgumentException(
                "A conditional expression must contain a condition and two branches.",
                nameof(element));
        }

        return new ConditionalExpressionBlueprint(
            Map(expressions[0]),
            Map(expressions[1]),
            Map(expressions[2]));
    }

    private ThrowExpressionBlueprint MapThrowExpression(ParsedElement element)
    {
        if (element.Children.Count != 1 || !IsExpression(element.Children[0]))
        {
            throw new ArgumentException(
                "A throw expression must contain exactly one exception expression.",
                nameof(element));
        }

        return new ThrowExpressionBlueprint(Map(element.Children[0]));
    }

    private SwitchExpressionBlueprint MapSwitchExpression(ParsedElement element)
    {
        if (element.Children.Count == 0 || !IsExpression(element.Children[0]))
        {
            throw new ArgumentException(
                "A switch expression must contain an input expression.",
                nameof(element));
        }

        var result = new SwitchExpressionBlueprint(Map(element.Children[0]));
        foreach (ParsedElement arm in element.Children.Skip(1))
        {
            if (arm.Kind != ElementKind.SwitchExpressionArm
                || arm.Children.Count is < 2 or > 3
                || !IsExpression(arm.Children[^1]))
            {
                throw new ArgumentException("Invalid switch expression arm.", nameof(element));
            }

            ExpressionBlueprint? guard = null;
            if (arm.Children.Count == 3)
            {
                ParsedElement whenClause = arm.Children[1];
                if (whenClause.Kind != ElementKind.WhenClause
                    || whenClause.Children.Count != 1
                    || !IsExpression(whenClause.Children[0]))
                {
                    throw new ArgumentException("Invalid switch expression guard.", nameof(element));
                }

                guard = Map(whenClause.Children[0]);
            }

            var armBlueprint = new SwitchExpressionArmBlueprint(
                arm.Children[0].Text,
                guard,
                Map(arm.Children[^1]));
            MapperHelper.SetLocation(armBlueprint, arm);
            if (arm.Children[0] is SwitchPatternElement pattern)
            {
                foreach (ParsedElement type in pattern.TypeReferences.Where(CanMapPatternType))
                {
                    armBlueprint.AddPatternType(_typeReferenceMapper.Map(type));
                }

                foreach (ParsedElement expression in pattern.ExpressionReferences)
                {
                    armBlueprint.AddPatternExpression(Map(expression));
                }
            }
            result.AddArm(armBlueprint);
        }

        return result;
    }

    private static bool CanMapPatternType(ParsedElement type)
    {
        if (!TypeReferenceMapper.IsType(type))
        {
            return false;
        }

        if (type is GenericNameElement generic)
        {
            return generic.ArgumentTypes.All(CanMapPatternType);
        }

        if (type.Kind is ElementKind.ArrayType or ElementKind.NullableType)
        {
            ParsedElement? child = type.Children.FirstOrDefault(
                TypeReferenceMapper.IsType);
            return child is not null && CanMapPatternType(child);
        }

        if (type.Kind == ElementKind.QualifiedName)
        {
            return type.Children.OfType<GenericNameElement>().All(CanMapPatternType);
        }

        return true;
    }

    private CastExpressionBlueprint MapCast(ParsedElement element)
    {
        ParsedElement? type = element.Children.FirstOrDefault(
            TypeReferenceMapper.IsType);
        ParsedElement? operand = element.Children.FirstOrDefault(
            child => IsExpression(child));
        if (type is null || operand is null)
        {
            throw new ArgumentException(
                "A cast expression must contain a target type and an operand.",
                nameof(element));
        }

        return new CastExpressionBlueprint(
            _typeReferenceMapper.Map(type),
            Map(operand));
    }

    private TypeCheckExpressionBlueprint MapTypeCheck(ParsedElement element)
    {
        ParsedElement operand = element.Children
            .FirstOrDefault(child => IsExpression(child))
            ?? throw new ArgumentException(
                "A type check must contain an operand.",
                nameof(element));
        string pattern = element is IsExpressionElement isExpression
            ? isExpression.Pattern
            : element.Text;

        return new TypeCheckExpressionBlueprint(Map(operand), pattern);
    }

    private AwaitExpressionBlueprint MapAwait(ParsedElement element)
    {
        ParsedElement operand = element.Children
            .SingleOrDefault(child => IsExpression(child))
            ?? throw new ArgumentException(
                "An await expression must contain exactly one operand.",
                nameof(element));
        return new AwaitExpressionBlueprint(Map(operand));
    }

    private ConditionalAccessExpressionBlueprint MapConditionalAccess(
        ParsedElement element)
    {
        ParsedElement[] expressions = element.Children
            .Where(child => IsExpression(child))
            .ToArray();
        if (expressions.Length != 2)
        {
            throw new ArgumentException(
                "A conditional access must contain a receiver and an access.",
                nameof(element));
        }

        return new ConditionalAccessExpressionBlueprint(
            Map(expressions[0]),
            Map(expressions[1]));
    }

    private ImplicitObjectCreationExpressionBlueprint MapImplicitObjectCreation(
        ParsedElement element)
    {
        var creation = new ImplicitObjectCreationExpressionBlueprint();
        ParsedElement? arguments = element.Children.FirstOrDefault(
            child => child.Kind == ElementKind.ArgumentList);
        if (arguments is not null)
        {
            foreach (ParsedElement argument in arguments.Children)
            {
                creation.AddArgument(Map(argument));
            }
        }

        return creation;
    }

    private ArrayCreationExpressionBlueprint MapArrayCreation(
        ParsedElement element)
    {
        ParsedElement? type = element.Children.FirstOrDefault(
            TypeReferenceMapper.IsType);
        ParsedElement? initializer = element.Children.FirstOrDefault(
            child => child.Kind == ElementKind.Initializer);

        var creation = new ArrayCreationExpressionBlueprint(
            type is null ? null : _typeReferenceMapper.Map(type));

        if (initializer is not null)
        {
            foreach (ParsedElement item in initializer.Children
                .Where(child => IsExpression(child)))
            {
                creation.AddElement(Map(item));
            }
        }

        return creation;
    }

    private ArrayInitializerExpressionBlueprint MapArrayInitializer(
        ParsedElement element)
    {
        var initializer = new ArrayInitializerExpressionBlueprint();
        bool addedElement = false;

        foreach (ParsedElement child in element.Children)
        {
            if (IsExpression(child))
            {
                initializer.AddElement(Map(child));
                addedElement = true;
                continue;
            }

            foreach (ParsedElement descendant in GetExpressionDescendants(child))
            {
                if (IsExpression(descendant))
                {
                    initializer.AddElement(Map(descendant));
                    addedElement = true;
                }
            }
        }

        if (!addedElement && element.Children.Count > 0)
        {
            throw new NotSupportedException(
                $"Array initializers do not support elements of kind {element.Children[0].Kind}.");
        }

        return initializer;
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

    private InterpolatedStringExpressionBlueprint MapInterpolatedString(
        ParsedElement element)
    {
        var interpolatedString = new InterpolatedStringExpressionBlueprint();

        foreach (ParsedElement part in element.Children)
        {
            switch (part.Kind)
            {
                case ElementKind.InterpolatedText:
                    break;

                case ElementKind.Interpolation:
                    MapInterpolation(part, interpolatedString);
                    break;

                default:
                    throw new NotSupportedException(
                        $"Interpolated strings do not support parts of kind {part.Kind}.");
            }
        }

        return interpolatedString;
    }

    private void MapInterpolation(
        ParsedElement element,
        InterpolatedStringExpressionBlueprint interpolatedString)
    {
        ParsedElement expression = element.Children
            .SingleOrDefault(child => IsExpression(child))
            ?? throw new ArgumentException(
                "An interpolation must contain exactly one supported expression.",
                nameof(element));

        interpolatedString.AddInterpolation(Map(expression));
    }

    private ExpressionBlueprint MapWrappedExpression(ParsedElement element)
    {
        List<ParsedElement> expressions = GetExpressionChildren(element);
        if (expressions.Count == 0)
        {
            expressions = GetExpressionDescendants(element)
                .Where(child => IsExpression(child))
                .ToList();
        }

        ParsedElement expression = expressions.SingleOrDefault()
            ?? throw new ArgumentException(
                $"{element.Kind} must contain exactly one expression.",
                nameof(element));

        return Map(expression);
    }

    private static OperatorElement GetOperator(ParsedElement element) =>
        element as OperatorElement
        ?? throw new ArgumentException(
            $"Expected an OperatorElement for {element.Kind}.",
            nameof(element));

    private static List<ParsedElement> GetExpressionChildren(ParsedElement element) =>
        element.Children
            .Where(child => IsExpression(child))
            .ToList();

    private static BinaryOperatorKind MapBinaryOperator(string operation) =>
        operation switch
        {
            "+" => BinaryOperatorKind.Add,
            "-" => BinaryOperatorKind.Subtract,
            "*" => BinaryOperatorKind.Multiply,
            "/" => BinaryOperatorKind.Divide,
            "%" => BinaryOperatorKind.Remainder,
            "==" => BinaryOperatorKind.Equal,
            "!=" => BinaryOperatorKind.NotEqual,
            "<" => BinaryOperatorKind.LessThan,
            "<=" => BinaryOperatorKind.LessThanOrEqual,
            ">" => BinaryOperatorKind.GreaterThan,
            ">=" => BinaryOperatorKind.GreaterThanOrEqual,
            "&&" => BinaryOperatorKind.LogicalAnd,
            "||" => BinaryOperatorKind.LogicalOr,
            "&" => BinaryOperatorKind.BitwiseAnd,
            "|" => BinaryOperatorKind.BitwiseOr,
            "^" => BinaryOperatorKind.ExclusiveOr,
            "<<" => BinaryOperatorKind.LeftShift,
            ">>" => BinaryOperatorKind.RightShift,
            ">>>" => BinaryOperatorKind.UnsignedRightShift,
            "??" => BinaryOperatorKind.NullCoalescing,
            _ => throw new NotSupportedException(
                $"Binary operator '{operation}' is not supported.")
        };

    private static AssignmentOperatorKind MapAssignmentOperator(string operation) =>
        operation switch
        {
            "=" => AssignmentOperatorKind.Assign,
            "+=" => AssignmentOperatorKind.Add,
            "-=" => AssignmentOperatorKind.Subtract,
            "*=" => AssignmentOperatorKind.Multiply,
            "/=" => AssignmentOperatorKind.Divide,
            "%=" => AssignmentOperatorKind.Remainder,
            "&=" => AssignmentOperatorKind.BitwiseAnd,
            "|=" => AssignmentOperatorKind.BitwiseOr,
            "^=" => AssignmentOperatorKind.ExclusiveOr,
            "<<=" => AssignmentOperatorKind.LeftShift,
            ">>=" => AssignmentOperatorKind.RightShift,
            ">>>=" => AssignmentOperatorKind.UnsignedRightShift,
            "??=" => AssignmentOperatorKind.NullCoalescing,
            _ => throw new NotSupportedException(
                $"Assignment operator '{operation}' is not supported.")
        };

    private static UnaryOperatorKind MapUnaryOperator(
        string operation,
        ElementKind kind) =>
        operation switch
        {
            "+" => UnaryOperatorKind.Plus,
            "-" => UnaryOperatorKind.Negate,
            "!" => UnaryOperatorKind.LogicalNot,
            "~" => UnaryOperatorKind.BitwiseNot,
            "++" when kind == ElementKind.PostfixUnaryExpression
                => UnaryOperatorKind.PostIncrement,
            "++" => UnaryOperatorKind.PreIncrement,
            "--" when kind == ElementKind.PostfixUnaryExpression
                => UnaryOperatorKind.PostDecrement,
            "--" => UnaryOperatorKind.PreDecrement,
            "&" => UnaryOperatorKind.AddressOf,
            "*" => UnaryOperatorKind.Dereference,
            _ => throw new NotSupportedException(
                $"Unary operator '{operation}' is not supported.")
        };
}
