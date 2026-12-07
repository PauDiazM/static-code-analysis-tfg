using Factories.Languages;
using IR.Blueprints;
using IR.Blueprints.Callables;
using IR.Blueprints.Organization;
using IR.Blueprints.Types;

namespace IR.ReferenceResolution;

public class ReferenceResolver
{
    private readonly SymbolTable _symbolTable = new();

    public void Resolve(IEnumerable<FileBlueprint> files)
    {

        _symbolTable.Clear();

        var fileList = files.ToList();

        // First pass: index declarations.
        foreach (var file in fileList)
            IndexFile(file);

        // Second pass: resolve references.
        foreach (var file in fileList)
            ResolveFile(file);
    }

    private void IndexFile(FileBlueprint file)
    {
        foreach (var declaration in file.Declarations)
        {
            IndexDeclaration(file.LanguageId, declaration);
        }
    }

    private void IndexDeclaration(
        Language language,
        Blueprint declaration,
        NamespaceBlueprint? @namespace = null)
    {
        if(!DetermineAccessibility(declaration))
        {
            return;
        }
        switch (declaration)
        {
            case NamespaceBlueprint namespaceBlueprint:
                IndexNamespace(language, namespaceBlueprint);
                break;

            case NamedBlueprint namedBlueprint:
                var key = new SymbolKey(namedBlueprint.Name, language, @namespace?.Name);
                _symbolTable.TryAdd(key, declaration);
                break;
        }
    }

    private void IndexNamespace(Language language, NamespaceBlueprint namespaceBlueprint)
    {
        foreach (var declaration in namespaceBlueprint.Declarations)
        {
            IndexDeclaration(language, declaration, namespaceBlueprint);
        }
    }

    private bool DetermineAccessibility(Blueprint declaration)
    {
        return declaration is not CompoundTypeBlueprint compoundType ||
           !compoundType.Characteristics.HasFlag(
               CompoundTypeCharacteristics.File);
    }

    private void ResolveFile(FileBlueprint file)
    {
        // TODO: Find references and resolve them.
    }
}