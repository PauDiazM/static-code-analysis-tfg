
using System.Text;
using IR;
using IR.Callables;
using IR.Members;
using IR.Organization;
using IR.References;
using IR.Types;
using IR.Variables;

namespace Presentation;

enum LocationOptions
{
    None,
    Span,
    LineAndCol,
    All
}

public class FileBlueprintConsolePrinter
{
    public void Print(FileBlueprint file)
    {
        ArgumentNullException.ThrowIfNull(file);

        StringBuilder builder = new();

        builder.AppendLine($"File Name: {file.FileName}");
        builder.AppendLine($"File Path: {file.FilePath}");
        builder.AppendLine($"Language: {file.LanguageId}");
        builder.AppendLine(GetLocationInfo(file, LocationOptions.All));
        builder.AppendLine();

        PrintImports(file, builder);

        foreach (Blueprint declaration in file.Declarations)
        {
            PrintDeclaration(declaration, builder, 0);
        }

        Console.Write(builder.ToString());
    }

    private static void PrintImports(FileBlueprint file, StringBuilder builder)
    {
        if (file.Imports.Count == 0)
            return;

        builder.AppendLine("Imports:");

        foreach (ImportBlueprint import in file.Imports)
        {
            builder.Append("  ");

            if (import.IsGlobal)
                builder.Append("global ");

            if (import.IsStatic)
                builder.Append("static ");

            builder.Append(import.ImportedName + 
                GetLocationInfo(import, LocationOptions.LineAndCol));

            if (!string.IsNullOrWhiteSpace(import.Alias))
                builder.Append($" as {import.Alias}");

            builder.AppendLine();
        }

        builder.AppendLine();
    }

    private static void PrintDeclaration(
        Blueprint declaration,
        StringBuilder builder,
        int indentation)
    {
        switch (declaration)
        {
            case NamespaceBlueprint namespaceBlueprint:
                PrintNamespace(namespaceBlueprint, builder, indentation);
                break;

            case CompoundTypeBlueprint compoundType:
                PrintCompoundType(compoundType, builder, indentation);
                break;

            default:
                AppendLine(builder, indentation,
                    $"Unsupported declaration: {declaration.GetType().Name}");
                break;
        }

    }

    private static void PrintNamespace(
        NamespaceBlueprint namespaceBlueprint,
        StringBuilder builder,
        int indentation)
    {
        AppendLine(builder, indentation, $"Namespace: {namespaceBlueprint.Name}" + 
            GetLocationInfo(namespaceBlueprint, LocationOptions.LineAndCol));

        foreach (Blueprint declaration in namespaceBlueprint.Declarations)
        {
            PrintDeclaration(declaration, builder, indentation + 1);
        }
    }

    private static void PrintCompoundType(
        CompoundTypeBlueprint type,
        StringBuilder builder,
        int indentation)
    {
        AppendLine(builder, indentation, $"{type.Kind}: {type.Name}" + 
            GetLocationInfo(type, LocationOptions.LineAndCol));

        if (type.BaseTypes.Count > 0)
        {
            AppendLine(builder, indentation + 1, "Base types:");

            foreach (TypeReference baseType in type.BaseTypes)
            {
                AppendLine(builder, indentation + 2, FormatType(baseType));
            }
        }

        if (type.ImplementedInterfaces.Count > 0)
        {
            AppendLine(builder, indentation + 1, "Implemented interfaces:");

            foreach (TypeReference implementedInterface in type.ImplementedInterfaces)
            {
                AppendLine(builder, indentation + 2, FormatType(implementedInterface));
            }
        }

        foreach (FieldBlueprint field in type.Fields)
        {
            PrintField(field, builder, indentation + 1);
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

    private static void PrintCallable(
        CallableBlueprint callable,
        string kind,
        StringBuilder builder,
        int indentation)
    {
        string parameters = string.Join(
            ", ",
            callable.Parameters.Select(
                parameter => $"{FormatType(parameter.Type)} {parameter.Name}"));
        string modifiers = callable.Modifiers == CallableModifiers.None
            ? string.Empty
            : $"{callable.Modifiers} ";
        string returnType = callable is ConstructorBlueprint or DestructorBlueprint
            ? string.Empty
            : $"{FormatType(callable.ReturnType)} ";
        string body = callable.Body is null
            ? string.Empty
            : $" | Statements: {callable.Body.Statements.Count}";

        AppendLine(
            builder,
            indentation,
            $"{kind}: {modifiers}{returnType}{callable.Name}({parameters}){body}" +
                GetLocationInfo(callable, LocationOptions.LineAndCol));
    }

    private static void PrintField(
        FieldBlueprint field,
        StringBuilder builder,
        int indentation)
    {
        string modifiers = field.Modifiers.Count > 0
            ? $"{string.Join(" ", field.Modifiers)} "
            : string.Empty;

        AppendLine(
            builder,
            indentation,
            $"Field: {modifiers}{FormatType(field.Type)} {field.Name}" + 
                GetLocationInfo(field, LocationOptions.LineAndCol));
    }

    private static void PrintProperty(
        PropertyBlueprint property,
        StringBuilder builder,
        int indentation)
    {
        AppendLine(
            builder,
            indentation,
            $"Property: {FormatType(property.Type)} {property.Name}" + 
                GetLocationInfo(property, LocationOptions.LineAndCol));

        if (property.Getter is not null)
        {
            AppendLine(
                builder,
                indentation + 1,
                GetAccessorModifiers(property.Getter) + 
                property.Getter.AccessorKind.ToString());
        }

        if (property.Setter is not null)
        {
            AppendLine(
                builder,
                indentation + 1,
                GetAccessorModifiers(property.Setter) +
                property.Setter.AccessorKind.ToString());
        }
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

            _ => type.GetType().Name
        };

        return type.IsNullable ? $"{result}?" : result;
    }

    private static void AppendLine(
        StringBuilder builder,
        int indentation,
        string text)
    {
        builder.Append(' ', indentation * 2);
        builder.AppendLine(text);
    }

    private static string GetAccessorModifiers(PropertyAccessorBlueprint accessor)
    {
        string modifiers = String.Empty;

        foreach(var modifier in accessor.Modifiers)
        {
            modifiers += modifier + " ";
        }

        return modifiers;
    }

    private static string GetLocationInfo(Blueprint bp, LocationOptions option)
    {   
        if(bp.Location is null)
            return string.Empty;

        switch(option)
        {
            case LocationOptions.Span:
                return(
                    $" | Span: [{bp.Location.Span.StartOffset}...{bp.Location.Span.EndOffset})"
                );

            case LocationOptions.LineAndCol:
                return(
                    $" | Lines: [{bp.Location.StartLine}...{bp.Location.EndLine}) " +
                    $"Columns: [{bp.Location.StartColumn}...{bp.Location.EndColumn})"
                );

            case LocationOptions.All:
                return(
                $" | Span: [{bp.Location.Span.StartOffset}...{bp.Location.Span.EndOffset}) " + 
                $"Lines: [{bp.Location.StartLine}...{bp.Location.EndLine}) " + 
                $"Columns: [{bp.Location.StartColumn}...{bp.Location.EndColumn})");
            
            default: 
                return String.Empty;
        }
    }
}
