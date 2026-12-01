namespace Parsers;

public class LoopElement(ElementKind kind) : ParsedElement(kind)
{
    private readonly List<ParsedElement> _initializations = [];
    private readonly List<ParsedElement> _updates = [];

    public IReadOnlyList<ParsedElement> Initializations => _initializations;

    public ParsedElement? Condition { get; set; }

    public IReadOnlyList<ParsedElement> Updates => _updates;

    public ParsedElement? IterationVariableType { get; set; }

    public IdentifierElement? IterationVariableName { get; set; }

    public ParsedElement? IterationSource { get; set; }

    public ParsedElement? Body { get; set; }

    public void AddInitialization(ParsedElement initialization)
    {
        ArgumentNullException.ThrowIfNull(initialization);
        _initializations.Add(initialization);
    }

    public void AddUpdate(ParsedElement update)
    {
        ArgumentNullException.ThrowIfNull(update);
        _updates.Add(update);
    }
}
