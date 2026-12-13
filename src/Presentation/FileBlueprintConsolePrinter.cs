using IR.Blueprints;
using System.Text;
using IR.Blueprints.Callables;
using IR.Blueprints.Expressions;
using IR.Blueprints.Members;
using IR.Blueprints.Organization;
using IR.Blueprints.References;
using IR.Blueprints.Statements;
using IR.Blueprints.Types;
using IR.Blueprints.Variables;
using IR.Blueprints.Location;
using Parsers;
using Source;

namespace Presentation;

public class FileBlueprintConsolePrinter
{
    public void Print(FileBlueprint file)
    {
        ArgumentNullException.ThrowIfNull(file);

        var builder = new StringBuilder();
        AppendLine(
            builder,
            0,
            $"{FormatLabelValue("File", file.FileName)}{GetLocationInfo(file)}");
        AppendLine(builder, 1, FormatLabelValue("Path", file.FilePath));
        AppendLine(builder, 1, FormatLabelValue("Language", file.LanguageId.ToString()));

        foreach (ImportBlueprint import in file.Imports)
        {
            PrintImport(import, builder, 1);
        }

        foreach (Blueprint declaration in file.Declarations)
        {
            PrintDeclaration(declaration, file, builder, 1);
        }

        foreach (StatementBlueprint statement in file.GlobalStatements)
        {
            AppendLine(builder, 1, "Global statement");
            PrintStatement(statement, builder, 2);
        }

        if(file.UnsupportedElements.Count > 0)
        {
            AppendLine(builder, 0, "\n=== Unsupported elements ===");
            foreach (UnknownElement element in file.UnsupportedElements)
            {
                AppendLine(
                    builder,
                    1,
                    $"{FormatLabelValue("Element", element.Kind.ToString())}" +
                    GetLocationInfo(element.Location));

                if (!string.IsNullOrWhiteSpace(element.Content))
                {
                    AppendLine(builder, 2, FormatLabelValue("Node Type", element.NodeKind));
                    AppendLine(builder, 2, FormatLabelValue("Text", element.Content));
                }
                if (!string.IsNullOrWhiteSpace(element.Reason))
                {
                    AppendLine(builder, 2, FormatLabelValue("Reason", element.Reason));
                }
            }
        } 
        Console.Write(builder.ToString());
    }

    private static void PrintImport(
        ImportBlueprint import,
        StringBuilder builder,
        int indentation)
    {
        string modifiers = string.Join(
            " ",
            new[]
            {
                import.IsGlobal ? "global" : null,
                import.IsStatic ? "static" : null
            }.Where(value => value is not null));
        string prefix = modifiers.Length == 0 ? string.Empty : $"{modifiers} ";
        string alias = import.Alias is null ? string.Empty : $" as {import.Alias}";

        AppendLine(
            builder,
            indentation,
            $"{FormatLabelValue("Import", $"{prefix}{import.ImportedName}{alias}")}" +
            GetLocationInfo(import));
        PrintReference(import.Declaration, "Declaration", builder, indentation + 1);
    }

    private static void PrintDeclaration(
        Blueprint declaration,
        FileBlueprint file,
        StringBuilder builder,
        int indentation)
    {
        switch (declaration)
        {
            case UnifiedNamespaceBlueprint unifiedNamespace:
                AppendLine(
                    builder,
                    indentation,
                    FormatLabelValue("Namespace", unifiedNamespace.Name));
                foreach (PartialNamespaceBlueprint partial in unifiedNamespace.PartialNamespaces)
                {
                    foreach (Blueprint child in partial.Declarations)
                    {
                        PrintDeclaration(child, file, builder, indentation + 1);
                    }
                }
                break;

            case PartialNamespaceBlueprint partialNamespace:
                AppendLine(
                    builder,
                    indentation,
                    $"{FormatLabelValue("Namespace", partialNamespace.Name)}" +
                    GetLocationInfo(partialNamespace));
                foreach (Blueprint child in partialNamespace.Declarations)
                {
                    PrintDeclaration(child, file, builder, indentation + 1);
                }
                break;

            case CompoundTypeBlueprint compoundType:
                PrintCompoundType(compoundType, builder, indentation);
                break;

            default:
                AppendLine(
                    builder,
                    indentation,
                    $"{FormatLabelValue("Declaration", declaration.GetType().Name)}" +
                    GetLocationInfo(declaration));
                break;
        }
    }

    private static void PrintCompoundType(
        CompoundTypeBlueprint type,
        StringBuilder builder,
        int indentation)
    {
        AppendLine(
            builder,
            indentation,
            $"{FormatLabelValue(type.Kind.ToString(), type.Name)}{GetLocationInfo(type)}");

        if (type.Characteristics != CompoundTypeCharacteristics.None)
        {
            AppendLine(
                builder,
                indentation + 1,
                FormatLabelValue("Characteristics", type.Characteristics.ToString()));
        }

        PrintTypes("Base types", type.BaseTypes, builder, indentation + 1);
        PrintTypes(
            "Implemented interfaces",
            type.ImplementedInterfaces,
            builder,
            indentation + 1);

        foreach (FieldBlueprint field in type.Fields)
        {
            PrintVariable(field, "Field", builder, indentation + 1);
        }

        foreach (PropertyBlueprint property in type.Properties)
        {
            PrintProperty(property, builder, indentation + 1);
        }

        foreach (MethodBlueprint method in type.Methods)
        {
            PrintCallable(method, "Method", builder, indentation + 1);
        }

        foreach (ConstructorBlueprint constructor in type.Constructors)
        {
            PrintCallable(constructor, "Constructor", builder, indentation + 1);
        }

        foreach (DestructorBlueprint destructor in type.Destructors)
        {
            PrintCallable(destructor, "Destructor", builder, indentation + 1);
        }
    }

    private static void PrintTypes(
        string label,
        IEnumerable<TypeReference> types,
        StringBuilder builder,
        int indentation)
    {
        foreach (TypeReference type in types)
        {
            AppendLine(builder, indentation, FormatLabelValue(label, FormatType(type)));
            PrintTypeReference(type, builder, indentation + 1);
        }
    }

    private static void PrintProperty(
        PropertyBlueprint property,
        StringBuilder builder,
        int indentation)
    {
        string modifiers = FormatModifiers(property.Modifiers);
        AppendLine(
            builder,
            indentation,
            $"{FormatLabelValue("Property", $"{modifiers}{FormatType(property.Type)} {property.Name}")}" +
            GetLocationInfo(property));
        PrintTypeReference(property.Type, builder, indentation + 1);

        if (property.Getter is not null)
        {
            PrintAccessor(property.Getter, builder, indentation + 1);
        }

        if (property.Setter is not null)
        {
            PrintAccessor(property.Setter, builder, indentation + 1);
        }

        if (property.InitialValue is not null)
        {
            AppendLine(builder, indentation + 1, "Initial value");
            PrintExpression(
                property.InitialValue,
                builder,
                indentation + 2);
        }
    }

    private static void PrintAccessor(
        PropertyAccessorBlueprint accessor,
        StringBuilder builder,
        int indentation)
    {
        AppendLine(
            builder,
            indentation,
            FormatLabelValue(
                "Accessor",
                $"{FormatModifiers(accessor.Modifiers)}{accessor.AccessorKind}"));
        if (accessor.Body is not null)
        {
            PrintStatement(accessor.Body, builder, indentation + 1);
        }
    }

    private static void PrintCallable(
        CallableBlueprint callable,
        string kind,
        StringBuilder builder,
        int indentation)
    {
        string modifiers = callable.Modifiers == CallableModifiers.None
            ? string.Empty
            : $"{callable.Modifiers} ";
        string returnType = callable is ConstructorBlueprint or DestructorBlueprint
            ? string.Empty
            : $"{FormatType(callable.ReturnType)} ";
        AppendLine(
            builder,
            indentation,
            $"{FormatLabelValue(kind, $"{modifiers}{returnType}{callable.Name}")}" +
            GetLocationInfo(callable));

        if (callable.ReturnType is not NamedTypeReference)
        {
            AppendLine(builder, indentation + 1, "Return type details");
            PrintTypeReference(callable.ReturnType, builder, indentation + 2);
        }

        foreach (ParameterBlueprint parameter in callable.Parameters)
        {
            PrintVariable(parameter, "Parameter", builder, indentation + 1);
            if (parameter.PassingModifiers.Count > 0)
            {
                AppendLine(
                    builder,
                    indentation + 2,
                    FormatLabelValue(
                        "Passing modifiers",
                        string.Join(" ", parameter.PassingModifiers)));
            }
        }

        if (callable.Body is not null)
        {
            AppendLine(builder, indentation + 1, "Body");
            PrintStatement(callable.Body, builder, indentation + 2);
        }
    }

    private static void PrintVariable(
        VariableBlueprint variable,
        string kind,
        StringBuilder builder,
        int indentation)
    {
        string modifiers = variable.Modifiers == VariableModifiers.None
            ? string.Empty
            : $"{variable.Modifiers} ";
        AppendLine(
            builder,
            indentation,
            $"{FormatLabelValue(kind, $"{modifiers}{FormatType(variable.Type)} {variable.Name}")}" +
            (variable is FieldBlueprint ? GetLocationInfo(variable) : string.Empty));
        PrintTypeReference(variable.Type, builder, indentation + 1);

        if (variable.IsMutable.HasValue)
        {
            AppendLine(builder, indentation + 1, $"Mutable: {variable.IsMutable.Value}");
        }

        if (variable.InitialValue is not null)
        {
            AppendLine(builder, indentation + 1, "Initial value");
            PrintExpression(variable.InitialValue, builder, indentation + 2);
        }
    }

    private static void PrintStatement(
        StatementBlueprint statement,
        StringBuilder builder,
        int indentation)
    {
        switch (statement)
        {
            case BlockStatementBlueprint block:
                AppendLine(builder, indentation, "Block");
                foreach (StatementBlueprint child in block.Statements)
                {
                    PrintStatement(child, builder, indentation + 1);
                }
                break;

            case VariableDeclarationStatementBlueprint declaration:
                AppendLine(
                    builder,
                    indentation,
                    "Variable declaration");
                foreach (LocalVariableBlueprint variable in declaration.Variables)
                {
                    PrintVariable(variable, "Local Variable", builder, indentation + 1);
                }
                break;

            case ExpressionStatementBlueprint expressionStatement:
                AppendLine(
                    builder,
                    indentation,
                    "Expression statement");
                if (expressionStatement.Expression is not null)
                {
                    PrintExpression(
                        expressionStatement.Expression,
                        builder,
                        indentation + 1);
                }
                break;

            case ReturnStatementBlueprint returnStatement:
                AppendLine(builder, indentation, "Return");
                if (returnStatement.Expression is not null)
                {
                    PrintExpression(
                        returnStatement.Expression,
                        builder,
                        indentation + 1);
                }
                break;

            case ThrowStatementBlueprint throwStatement:
                AppendLine(builder, indentation, "Throw");
                if (throwStatement.Expression is not null)
                {
                    PrintExpression(
                        throwStatement.Expression,
                        builder,
                        indentation + 1);
                }
                break;

            case SimpleStatementBlueprint simple:
                AppendLine(builder, indentation, simple.Kind.ToString());
                break;

            case SwitchStatementBlueprint switchStatement:
                AppendLine(builder, indentation, "Switch");
                PrintExpression(switchStatement.Expression, builder, indentation + 1);
                foreach (SwitchSectionBlueprint section in switchStatement.Sections)
                {
                    AppendLine(
                        builder,
                        indentation + 1,
                        section.IsDefault ? "Default" : "Case");
                    foreach (ExpressionBlueprint label in section.Labels)
                    {
                        PrintExpression(label, builder, indentation + 2);
                    }
                    foreach (StatementBlueprint child in section.Statements)
                    {
                        PrintStatement(child, builder, indentation + 2);
                    }
                }
                break;

            case TryStatementBlueprint tryStatement:
                AppendLine(builder, indentation, "Try");
                PrintStatement(tryStatement.Body, builder, indentation + 1);
                foreach (CatchClauseBlueprint catchClause in tryStatement.Catches)
                {
                    string label = catchClause.ExceptionType is null
                        ? "Catch"
                        : $"Catch: {FormatType(catchClause.ExceptionType)}";
                    AppendLine(builder, indentation + 1, label);
                    if (catchClause.VariableName is not null)
                    {
                        AppendLine(
                            builder,
                            indentation + 2,
                            FormatLabelValue("Variable", catchClause.VariableName));
                    }
                    if (catchClause.Body is not null)
                    {
                        PrintStatement(catchClause.Body, builder, indentation + 2);
                    }
                }
                if (tryStatement.Finally is not null)
                {
                    AppendLine(builder, indentation + 1, "Finally");
                    PrintStatement(tryStatement.Finally, builder, indentation + 2);
                }
                break;

            case ConditionalStatementBlueprint conditional:
                AppendLine(
                    builder,
                    indentation,
                    "Conditional");
                if (conditional.Condition is not null)
                {
                    AppendLine(builder, indentation + 1, "Condition");
                    PrintExpression(conditional.Condition, builder, indentation + 2);
                }
                if (conditional.WhenTrue is not null)
                {
                    AppendLine(builder, indentation + 1, "When true");
                    PrintStatement(conditional.WhenTrue, builder, indentation + 2);
                }
                if (conditional.WhenFalse is not null)
                {
                    AppendLine(builder, indentation + 1, "When false");
                    PrintStatement(conditional.WhenFalse, builder, indentation + 2);
                }
                break;

            case LoopStatementBlueprint loop:
                PrintLoop(loop, builder, indentation);
                break;

            case UnsupportedStatementBlueprint unsupported:
                AppendLine(builder, indentation,
                    FormatLabelValue("Unsupported statement", unsupported.Kind));
                break;

            default:
                AppendLine(
                    builder,
                    indentation,
                    $"Statement: {statement.GetType().Name}");
                break;
        }
    }

    private static void PrintLoop(
        LoopStatementBlueprint loop,
        StringBuilder builder,
        int indentation)
    {
        AppendLine(builder, indentation, $"Loop: {loop.Kind}");

        foreach (StatementBlueprint initialization in loop.Initializations)
        {
            AppendLine(builder, indentation + 1, "Initialization");
            PrintStatement(initialization, builder, indentation + 2);
        }

        if (loop.Condition is not null)
        {
            AppendLine(builder, indentation + 1, "Condition");
            PrintExpression(loop.Condition, builder, indentation + 2);
        }

        if (loop.IterationVariable is not null)
        {
            PrintVariable(
                loop.IterationVariable,
                "Iteration variable",
                builder,
                indentation + 1);
        }

        if (loop.IterationSource is not null)
        {
            AppendLine(builder, indentation + 1, "Iteration source");
            PrintExpression(loop.IterationSource, builder, indentation + 2);
        }

        foreach (ExpressionBlueprint update in loop.Updates)
        {
            AppendLine(builder, indentation + 1, "Update");
            PrintExpression(update, builder, indentation + 2);
        }

        if (loop.Body is not null)
        {
            AppendLine(builder, indentation + 1, "Body");
            PrintStatement(loop.Body, builder, indentation + 2);
        }
    }

    private static void PrintExpression(
        ExpressionBlueprint expression,
        StringBuilder builder,
        int indentation)
    {
        string description = expression switch
        {
            AssignmentExpressionBlueprint assignment =>
                FormatLabelValue("Assignment", assignment.OperatorKind.ToString()),
            BinaryExpressionBlueprint binary =>
                FormatLabelValue("Binary expression", binary.OperatorKind.ToString()),
            IdentifierExpressionBlueprint identifier =>
                FormatLabelValue("Identifier", identifier.Identifier),
            InvocationExpressionBlueprint => "Invocation",
            LiteralExpressionBlueprint literal =>
                FormatLabelValue("Literal", FormatLiteral(literal.Value)),
            MemberAccessExpressionBlueprint memberAccess =>
                FormatLabelValue("Member access", memberAccess.Name),
            IndexerExpressionBlueprint => "Indexer",
            ArrayInitializerExpressionBlueprint => "Array initializer",
            InterpolatedStringExpressionBlueprint => "Interpolated string",
            ConditionalExpressionBlueprint => "Conditional expression",
            ThrowExpressionBlueprint => "Throw expression",
            SwitchExpressionBlueprint => "Switch expression",
            CastExpressionBlueprint cast =>
                FormatLabelValue("Cast", FormatType(cast.TargetType)),
            TypeCheckExpressionBlueprint typeCheck =>
                FormatLabelValue("Type check", typeCheck.Pattern),
            AwaitExpressionBlueprint => "Await",
            ConditionalAccessExpressionBlueprint => "Conditional access",
            ArrayCreationExpressionBlueprint creation =>
                creation.ArrayType is null
                    ? "Array creation"
                    : FormatLabelValue("Array creation", FormatType(creation.ArrayType)),
            ImplicitObjectCreationExpressionBlueprint => "Implicit object creation",
            ObjectCreationExpressionBlueprint creation =>
                FormatLabelValue("Object creation", FormatType(creation.InstantiatedType)),
            UnaryExpressionBlueprint unary =>
                FormatLabelValue("Unary expression", unary.OperatorKind.ToString()),
            UnsupportedExpressionBlueprint unsupported =>
                FormatLabelValue("Unsupported expression", unsupported.Kind),
            _ => $"Expression: {expression.GetType().Name}"
        };

        if (expression.ResultType is not null)
        {
            description +=
                $" | {FormatLabelValue("Result type", FormatType(expression.ResultType))}";
        }

        AppendLine(builder, indentation, description);

        switch (expression)
        {
            case AssignmentExpressionBlueprint assignment:
                PrintOptionalExpression("Left operand", assignment.LeftOperand, builder, indentation);
                PrintOptionalExpression("Right operand", assignment.RightOperand, builder, indentation);
                break;

            case BinaryExpressionBlueprint binary:
                PrintOptionalExpression("Left operand", binary.LeftOperand, builder, indentation);
                PrintOptionalExpression("Right operand", binary.RightOperand, builder, indentation);
                break;

            case IdentifierExpressionBlueprint identifier:
                PrintReference(identifier.Declaration, "Declaration", builder, indentation + 1);
                break;

            case InvocationExpressionBlueprint invocation:
                PrintOptionalExpression("Target", invocation.Target, builder, indentation);
                foreach (ExpressionBlueprint argument in invocation.Arguments)
                {
                    AppendLine(builder, indentation + 1, "Argument");
                    PrintExpression(argument, builder, indentation + 2);
                }
                PrintReference(invocation.Callable, "Callable", builder, indentation + 1);
                break;

            case MemberAccessExpressionBlueprint memberAccess:
                PrintOptionalExpression(
                    "Parent expression",
                    memberAccess.ParentExpression,
                    builder,
                    indentation);
                PrintReference(memberAccess.Declaration, "Declaration", builder, indentation + 1);
                break;

            case IndexerExpressionBlueprint indexer:
                PrintOptionalExpression("Target", indexer.Target, builder, indentation);
                foreach (ExpressionBlueprint index in indexer.Indices)
                {
                    AppendLine(builder, indentation + 1, "Index");
                    PrintExpression(index, builder, indentation + 2);
                }
                break;

            case ConditionalExpressionBlueprint conditional:
                PrintOptionalExpression("Condition", conditional.Condition, builder, indentation);
                PrintOptionalExpression("When true", conditional.WhenTrue, builder, indentation);
                PrintOptionalExpression("When false", conditional.WhenFalse, builder, indentation);
                break;

            case ThrowExpressionBlueprint throwExpression:
                PrintOptionalExpression("Exception", throwExpression.Exception, builder, indentation);
                break;

            case SwitchExpressionBlueprint switchExpression:
                PrintOptionalExpression("Input", switchExpression.Expression, builder, indentation);
                foreach (SwitchExpressionArmBlueprint arm in switchExpression.Arms)
                {
                    AppendLine(builder, indentation + 1, FormatLabelValue("Pattern", arm.Pattern));
                    foreach (TypeReference type in arm.PatternTypes)
                    {
                        AppendLine(builder, indentation + 2, "Pattern type");
                        PrintTypeReference(type, builder, indentation + 3);
                    }
                    foreach (ExpressionBlueprint reference in arm.PatternExpressions)
                    {
                        AppendLine(builder, indentation + 2, "Pattern reference");
                        PrintExpression(reference, builder, indentation + 3);
                    }
                    PrintOptionalExpression("Guard", arm.Guard, builder, indentation + 1);
                    PrintOptionalExpression("Value", arm.Value, builder, indentation + 1);
                }
                break;

            case CastExpressionBlueprint cast:
                AppendLine(
                    builder,
                    indentation + 1,
                    FormatLabelValue("Target type", FormatType(cast.TargetType)));
                PrintOptionalExpression("Operand", cast.Operand, builder, indentation);
                break;

            case TypeCheckExpressionBlueprint typeCheck:
                PrintOptionalExpression("Operand", typeCheck.Operand, builder, indentation);
                break;

            case AwaitExpressionBlueprint awaitExpression:
                PrintOptionalExpression("Operand", awaitExpression.Operand, builder, indentation);
                break;

            case ConditionalAccessExpressionBlueprint conditionalAccess:
                PrintOptionalExpression("Receiver", conditionalAccess.Receiver, builder, indentation);
                PrintOptionalExpression("When not null", conditionalAccess.WhenNotNull, builder, indentation);
                break;

            case ArrayCreationExpressionBlueprint arrayCreation:
                if (arrayCreation.ArrayType is not null)
                {
                    PrintTypeReference(
                        arrayCreation.ArrayType,
                        builder,
                        indentation + 1);
                }
                foreach (ExpressionBlueprint size in arrayCreation.SizeExpressions)
                {
                    AppendLine(builder, indentation + 1, "Size");
                    PrintExpression(size, builder, indentation + 2);
                }
                foreach (ExpressionBlueprint element in arrayCreation.Elements)
                {
                    AppendLine(builder, indentation + 1, "Element");
                    PrintExpression(element, builder, indentation + 2);
                }
                break;

            case ImplicitObjectCreationExpressionBlueprint implicitCreation:
                foreach (ExpressionBlueprint argument in implicitCreation.Arguments)
                {
                    AppendLine(builder, indentation + 1, "Argument");
                    PrintExpression(argument, builder, indentation + 2);
                }
                break;

            case ArrayInitializerExpressionBlueprint arrayInitializer:
                foreach (ExpressionBlueprint element in arrayInitializer.Elements)
                {
                    AppendLine(builder, indentation + 1, "Element");
                    PrintExpression(element, builder, indentation + 2);
                }
                break;

            case InterpolatedStringExpressionBlueprint interpolatedString:
                foreach (ExpressionBlueprint interpolation in interpolatedString.Interpolations)
                {
                    AppendLine(builder, indentation + 1, "Interpolation");
                    PrintExpression(interpolation, builder, indentation + 2);
                }
                break;

            case ObjectCreationExpressionBlueprint creation:
                AppendLine(
                    builder,
                    indentation + 1,
                    FormatLabelValue(
                        "Instantiated type",
                        FormatType(creation.InstantiatedType)));
                PrintTypeReference(creation.InstantiatedType, builder, indentation + 2);
                foreach (ExpressionBlueprint argument in creation.Arguments)
                {
                    AppendLine(builder, indentation + 1, "Argument");
                    PrintExpression(argument, builder, indentation + 2);
                }
                PrintReference(creation.Constructor, "Constructor", builder, indentation + 1);
                break;

            case UnaryExpressionBlueprint unary:
                PrintOptionalExpression("Operand", unary.Operand, builder, indentation);
                break;
        }
    }

    private static void PrintOptionalExpression(
        string label,
        ExpressionBlueprint? expression,
        StringBuilder builder,
        int indentation)
    {
        if (expression is null)
        {
            return;
        }

        AppendLine(builder, indentation + 1, label);
        PrintExpression(expression, builder, indentation + 2);
    }

    private static void PrintTypeReference(
        TypeReference type,
        StringBuilder builder,
        int indentation)
    {
        switch (type)
        {
            case GenericTypeReference generic:
                AppendLine(
                    builder,
                    indentation,
                    FormatLabelValue("Generic type", FormatType(generic)));
                AppendLine(
                    builder,
                    indentation + 1,
                    FormatLabelValue(
                        "Generic base",
                        FormatType(generic.GenericType)));
                PrintNestedTypeDetails(
                    generic.GenericType,
                    builder,
                    indentation + 2);
                foreach (TypeReference argument in generic.TypeArguments)
                {
                    AppendLine(
                        builder,
                        indentation + 1,
                        FormatLabelValue("Type argument", FormatType(argument)));
                    PrintNestedTypeDetails(argument, builder, indentation + 2);
                }
                break;

            case ArrayTypeReference array:
                AppendLine(
                    builder,
                    indentation,
                    FormatLabelValue("Array rank", array.Rank.ToString()));
                AppendLine(
                    builder,
                    indentation + 1,
                    FormatLabelValue(
                        "Element type",
                        FormatType(array.ElementType)));
                PrintNestedTypeDetails(
                    array.ElementType,
                    builder,
                    indentation + 2);
                break;
        }
    }

    private static void PrintNestedTypeDetails(
        TypeReference type,
        StringBuilder builder,
        int indentation)
    {
        if (type is GenericTypeReference or ArrayTypeReference)
        {
            PrintTypeReference(type, builder, indentation);
        }
        else if (type is NamedTypeReference { ResolvedType: not null } named)
        {
            PrintReference(named.ResolvedType, "Resolved type", builder, indentation);
        }
    }

    private static void PrintReference(
        Blueprint? reference,
        string label,
        StringBuilder builder,
        int indentation)
    {
        if (reference is null)
        {
            return;
        }

        string description = reference switch
        {
            NamedBlueprint named => $"{reference.GetType().Name} '{named.Name}'",
            _ => $"{reference.GetType().Name} ({reference.Id})"
        };
        AppendLine(builder, indentation, FormatLabelValue(label, description));
    }

    private static string FormatType(TypeReference type)
    {
        string result = type switch
        {
            NamedTypeReference namedType => namedType.Name,
            GenericTypeReference genericType =>
                $"{FormatType(genericType.GenericType)}" +
                $"<{string.Join(", ", genericType.TypeArguments.Select(FormatType))}>",
            ArrayTypeReference arrayType =>
                $"{FormatType(arrayType.ElementType)}[{new string(',', arrayType.Rank - 1)}]",
            UnsupportedTypeReference unsupported => $"[unsupported: {unsupported.Text}]",
            _ => type.GetType().Name
        };

        return type.IsNullable ? $"{result}?" : result;
    }

    private static string FormatModifiers(IEnumerable<string> modifiers)
    {
        string value = string.Join(" ", modifiers);
        return value.Length == 0 ? string.Empty : $"{value} ";
    }

    private static string FormatLiteral(object? value) =>
        value?.ToString() ?? "null";

    private static string FormatLabelValue(string label, string? value) =>
        string.IsNullOrWhiteSpace(value) ? label : $"{label}: {value}";

    private static string GetLocationInfo(Blueprint blueprint)
    {
        return GetLocationInfo(blueprint.Location);
    }

    private static string GetLocationInfo(SourceBlueprintLocation? location)
    {
        if (location is null)
        {
            return string.Empty;
        }

        return
            $" | Lines: [{location.StartLine}...{location.EndLine}) " +
            $"Columns: [{location.StartColumn}...{location.EndColumn})";
    }

    private static string GetLocationInfo(SourceLocation location)
    {
        return
            $" | Lines: [{location.StartLine}...{location.EndLine}) " +
            $"Columns: [{location.StartColumn}...{location.EndColumn})";
    }

    private static void AppendLine(
        StringBuilder builder,
        int indentation,
        string text)
    {
        builder.Append(' ', indentation * 2);
        builder.AppendLine(text);
    }
}
