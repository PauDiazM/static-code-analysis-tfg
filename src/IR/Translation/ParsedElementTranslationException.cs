using Parsers;

namespace Translation;

public sealed class ParsedElementTranslationException : InvalidOperationException
{
    private ParsedElementTranslationException(
        ParsedElement element,
        Exception innerException)
        : base(
            $"Translation failed for ParsedElement Kind={element.Kind}, " +
            $"Type={element.GetType().Name}, " +
            $"Line={element.Location.StartLine}, Column={element.Location.StartColumn}, " +
            $"Text={FormatText(element.Text)}.",
            innerException)
    {
    }

    public static ParsedElementTranslationException For(
        ParsedElement element,
        Exception innerException) =>
        new(element, innerException);

    private static string FormatText(string text)
    {
        if (text.Length <= 120)
            return $"'{text.Replace("\r", "\\r").Replace("\n", "\\n")}'";

        return $"'{text[..120].Replace("\r", "\\r").Replace("\n", "\\n")}...'";
    }
}
