using Factories.Languages;
using IR.Blueprints;
using IR.Blueprints.Callables;
using IR.Blueprints.Organization;
using IR.Blueprints.References;
using IR.Blueprints.Types;
using IR.Blueprints.Variables;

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
            IndexGlobalDeclarations(file);

        // Second pass: resolve references.
        foreach (var file in fileList)
            ResolveFile(file);
    }

    private void IndexGlobalDeclarations(FileBlueprint file)
    {
        foreach (var declaration in file.Declarations)
        {
            IndexDeclaration(file.LanguageId, declaration, "GLOBAL");
        }
    }

    private void IndexDeclaration(
        Language language,
        Blueprint declaration,
        string scope,
        NamespaceBlueprint? @namespace = null,
        SymbolTable? symbolTable = null)
    {
        if(!DetermineAccessibility(declaration, scope))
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
                if(scope.ToLower() == "global")
                    _symbolTable.TryAdd(key, declaration);
                else if(symbolTable != null)
                    symbolTable.TryAdd(key, declaration);
                break;
        }
    }

    private void IndexNamespace(Language language, 
        NamespaceBlueprint namespaceBlueprint)
    {   
        var key = new SymbolKey(namespaceBlueprint.Name, language);
        _symbolTable.TryAdd(key, namespaceBlueprint);
        
        foreach (var declaration in namespaceBlueprint.Declarations)
        {
            IndexDeclaration(language, declaration, "GLOBAL", namespaceBlueprint);
        }
    }

    private bool DetermineAccessibility(Blueprint declaration, string scope)
    {
        if(scope.ToLower() == "GLOBAL")
        {
         return declaration is not CompoundTypeBlueprint compoundType ||
           !compoundType.Characteristics.HasFlag(
               CompoundTypeCharacteristics.File);   
        }

        return true;
    }

    private SymbolTable IndexLocalDeclarations(FileBlueprint file)
    {
        SymbolTable localTable = new();
        foreach (var declaration in file.Declarations)
        {
            IndexDeclaration(file.LanguageId, declaration, 
                "LOCAL", null, localTable);
        }

        return localTable;
    }

    private void ResolveFile(FileBlueprint file)
    {
        SymbolTable localTable = IndexLocalDeclarations(file);
        TraverseChildren(file, blueprint => 
            ResolveBlueprint(blueprint, localTable));
    }

    private void TraverseChildren(
        Blueprint blueprint,
        Action<Blueprint> action)
    {
        foreach (var child in blueprint.GetChildren())
        {   
            action(child);
            TraverseChildren(child, action);
        }
    }

    private void ResolveBlueprint(Blueprint blueprint, 
        SymbolTable localTable)
    {
        switch(blueprint)
        {
            case CompoundTypeBlueprint compoundTypeBlueprint:
                ResolveCompoundTypeBlueprint(compoundTypeBlueprint, localTable);
                break;
            case ArrayTypeBlueprint arrayTypeBlueprint:
                ResolveArrayTypeBlueprint(arrayTypeBlueprint, localTable);
                break;
            case VariableBlueprint variableBlueprint:
                ResolveVariableBlueprint(variableBlueprint, localTable);
                break;
            case CallableBlueprint callableBlueprint:
                ResolveCallableBlueprint(callableBlueprint, localTable);
                break;
            case ImportBlueprint importBlueprint:
                ResolveImportBlueprint(importBlueprint);
                break;
        }
    }

    private void ResolveCompoundTypeBlueprint(
        CompoundTypeBlueprint blueprint,
        SymbolTable localTable)
    {
        foreach(var reference in blueprint.ImplementedInterfaces)
        {
            ResolveReference(reference, localTable, typeof(CompoundTypeBlueprint), blueprint);
        }

        foreach(var baseTypes in blueprint.BaseTypes)
        {
            ResolveReference(baseTypes, localTable, typeof(CompoundTypeBlueprint), blueprint);
        }
    }

    private void ResolveArrayTypeBlueprint(
        ArrayTypeBlueprint blueprint,
        SymbolTable localTable)
    {   
        ResolveReference(blueprint.ElementType, localTable, typeof(CompoundTypeBlueprint), blueprint);
    }

    private void ResolveVariableBlueprint(
        VariableBlueprint blueprint,
        SymbolTable localTable)
    {
        ResolveReference(blueprint.Type, localTable, typeof(CompoundTypeBlueprint), blueprint);
    }

    private void ResolveCallableBlueprint(
        CallableBlueprint blueprint,
        SymbolTable localTable)
    {
        ResolveReference(blueprint.ReturnType, localTable, typeof(CompoundTypeBlueprint), blueprint);
    }

    private void ResolveImportBlueprint(
        ImportBlueprint blueprint)
    {
        blueprint.Declaration = ResolveImport(blueprint.ImportedName, typeof(NamespaceBlueprint));
    }

    private void ResolveReference(TypeReference reference, 
        SymbolTable localTable,
        Type type,
        Blueprint blueprint)
    {
        if(reference is not NamedTypeReference namedReference)
            return;

        NamespaceBlueprint? parentNamespace = GetParentNamespace(blueprint);
        
        // Attempt to resolve the reference in the local symbol table first.
        var result = localTable.ResolveReference(
            namedReference.Name,
            type,
            parentNamespace != null ? new[] { parentNamespace.Name } : null);

        if(result == null)
        {
            // If not found in local, attempt to resolve in the current namespaces' parents.
            if(parentNamespace != null)
            {
                var currentNamespaceList = new List<NamespaceBlueprint> { parentNamespace };
                var parentNamespaces = GetParentNamespaces(currentNamespaceList);

                var namespaces = currentNamespaceList
                    .Concat(parentNamespaces)
                    .Select(ns => ns.Name)
                    .ToArray();

                result = _symbolTable.ResolveReference(
                    namedReference.Name,
                    type,
                    namespaces);
            }
        }

        if(result == null)
        {
            // If still not found, attempt to resolve in the imported namespaces.

            var imports = blueprint.Location.File?.Imports ?? Enumerable.Empty<ImportBlueprint>();
            string[] importNames = imports.Select(i => i.ImportedName).ToArray();
            
            result = _symbolTable.ResolveReference(
                namedReference.Name,
                type,
                importNames);
        }

        if(result != null && result is CompoundTypeBlueprint compoundType)
        {
            namedReference.ResolvedType = compoundType;
        }
        else
        {
            Console.WriteLine($"Warning: Unable to resolve reference '{namedReference.Name}' in type '{type}'.");
        }
    }

    private Blueprint? ResolveImport(string name,
        Type type)
    {
        var result = _symbolTable.ResolveReference(
            name,
            type);

        return result;
    }

    private NamespaceBlueprint? GetParentNamespace(Blueprint blueprint)
    {
        var current = blueprint.Parent;
        while (current != null)
        {
            if (current is NamespaceBlueprint parentNamespace)
            {
                return parentNamespace;
            }
            current = current.Parent;
        }
        return null;
    }

    private IEnumerable<NamespaceBlueprint> GetParentNamespaces(
        IEnumerable<NamespaceBlueprint> namespaces)
    {
        var parentNamespaces = new List<NamespaceBlueprint>();

        foreach (var ns in namespaces)
        {
            var current = ns.Parent;
            while (current != null)
            {
                if (current is NamespaceBlueprint parentNamespace)
                {
                    parentNamespaces.Add(parentNamespace);
                }
                current = current.Parent;
            }
        }

        return parentNamespaces.Distinct();
    }
}