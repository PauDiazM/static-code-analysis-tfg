using Parsers;

namespace Presentation;

public sealed class ParseResultConsolePrinter
{
    public void Print(ParseResult result)
    {
        Console.WriteLine("=== PARSED ELEMENTS ===");
        PrintElement(result.Root);

        if (result.Diagnostics.Count == 0)
        {
            return;
        }

        Console.WriteLine("\n=== PARSE DIAGNOSTICS ===");
        foreach (ParseDiagnostic diagnostic in result.Diagnostics)
        {
            string code = diagnostic.Code is null ? string.Empty : $" {diagnostic.Code}";
            string span = diagnostic.Location is null
                ? string.Empty
                : $" at {diagnostic.Location.Span.StartOffset}+{diagnostic.Location.Span.Length}";
            Console.WriteLine($"{diagnostic.Severity}{code}{span}: {diagnostic.Message}");
        }
    }

    private static void PrintElement(ParsedElement element, int depth = 0)
    {
        string indent = new(' ', depth * 2);
        string span = element.Location is null
            ? string.Empty
            : $" [{element.Location.Span.StartOffset}..{element.Location.Span.EndOffset})";
        string details = element switch
        {
            ImportElement import => $" {import.ImportedName}, IsGlobal: {import.IsGlobal}, IsStatic: {import.IsStatic}",
            ParameterElement parameter => $" {parameter.Name}: {parameter.Type}",
            VariableElement variable => $" Name: {variable.Name},Type: {variable.Type}, IsNullable: {variable.IsNullable}",
            PropertyElement property => $" Name: {property.Name}, Modifiers: {string.Join(", ", property.Modifiers)} " +
                $"Type: {property.Type}, IsNullable: {property.IsNullable}",
            DeclarationElement declaration => $" Name: {declaration.Name}, Modifiers: {string.Join(", ", declaration.Modifiers)}",
            IdentifierElement identifier => $" {identifier.Name}",
            LiteralElement literal => $" {literal.Value}",
            OperatorElement @operator => $" {@operator.Operator}",
            IsExpressionElement isExpression => $" {isExpression.Pattern}",
            AccessorElement accessorElement => $" Keyword: {accessorElement.Keyword}, Modifiers: {string.Join(", ", accessorElement.Modifiers)}",
            GenericNameElement genericName => GetGenericTypeInfo(genericName),
            _ => string.Empty
        };

        Console.WriteLine($"{indent}{element.Kind}{span}{details}");
        foreach (ParsedElement child in element.Children)
        {
            PrintElement(child, depth + 1);
        }
    }

    private static string GetGenericTypeInfo(GenericNameElement element)
    {
        string arguments = string.Join(", ",
            element.ArgumentTypes.Select(argument =>
                argument is GenericNameElement generic
                    ? $"[{GetGenericTypeInfo(generic)}]"
                    : argument.Text));

        return $"Base Type: {element.BaseType}, Arguments: {arguments}";
    }
}
