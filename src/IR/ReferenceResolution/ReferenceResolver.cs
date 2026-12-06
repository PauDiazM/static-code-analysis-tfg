using IR.Blueprints.Organization;
    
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
        // TODO: Extract declarations and add their symbols.
    }

    private void ResolveFile(FileBlueprint file)
    {
        // TODO: Find references and resolve them.
    }
}