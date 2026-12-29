using Factories.Languages;
using IR.Blueprints.Statements;
using Parsers;

namespace IR.Blueprints.Organization;

public class FileBlueprint : NamedBlueprint
{
    private readonly List<ImportBlueprint> _imports = [];
    private readonly List<Blueprint> _declarations = [];
    private readonly List<StatementBlueprint> _globalStatements = [];

    private readonly List<UnknownElement> _unsupportedElements = [];

    public FileBlueprint(
        string filePath,
        Language languageId) : base(Path.GetFileName(filePath))
    {
        FilePath = filePath ?? throw new ArgumentNullException(nameof(filePath));
        LanguageId = languageId;
    }

    public string FilePath { get; }

    public Language LanguageId { get; }

    public IReadOnlyList<ImportBlueprint> Imports => _imports.AsReadOnly();

    public IReadOnlyList<Blueprint> Declarations => _declarations.AsReadOnly();

    public IReadOnlyList<StatementBlueprint> GlobalStatements =>
        _globalStatements.AsReadOnly();

    public IEnumerable<PartialNamespaceBlueprint> Namespaces =>
        Declarations.OfType<PartialNamespaceBlueprint>();

    public IReadOnlyList<UnknownElement> UnsupportedElements => _unsupportedElements.AsReadOnly();

    public override IEnumerable<Blueprint> GetChildren()
    {
        var seen = new HashSet<Blueprint>(ReferenceEqualityComparer.Instance);

        foreach (ImportBlueprint import in _imports)
        {
            if (seen.Add(import))
            {
                yield return import;
            }
        }

        foreach (Blueprint declaration in _declarations)
        {
            if (seen.Add(declaration))
            {
                yield return declaration;
            }
        }

        foreach (StatementBlueprint statement in _globalStatements)
        {
            if (seen.Add(statement))
            {
                yield return statement;
            }
        }
    }

    public override string PrintLabel()
    {
        return FilePath;
    }

    public void AddImport(ImportBlueprint import) => AddUnique(_imports, import, nameof(import));

    public void AddDeclaration(Blueprint declaration) =>
    AddUnique(_declarations, declaration, nameof(declaration));

    public void AddGlobalStatement(StatementBlueprint statement)
    {
        ArgumentNullException.ThrowIfNull(statement);
        _globalStatements.Add(statement);
    }

    public void RemoveDeclaration(Blueprint declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration, nameof(declaration));

        if (!_declarations.Remove(declaration))
        {
            throw new ArgumentException(
                "The specified declaration does not exist in the file.",
                nameof(declaration));
        }
    }

    public void AddUnsupportedElement(UnknownElement element) =>
        _unsupportedElements.Add(element);

    private static void AddUnique<T>(List<T> items, T item, string parameterName)
        where T : Blueprint
    {
        ArgumentNullException.ThrowIfNull(item, parameterName);

        if (items.Any(existing => existing.Id == item.Id))
        {
            throw new ArgumentException(
                "An element with the same ID already exists.",
                parameterName);
        }

        items.Add(item);
    }
}