
using IR.Blueprints;
using IR.Blueprints.Organization;
using IR.Blueprints.Location;

namespace IR.Translation.PostProcessing;

public class PostProcessor
{
    public void Process(List<FileBlueprint> blueprints)
    {
        ProcessNamespaces(blueprints);
        AddFileToSourceLocations(blueprints);
        AddParentInformation(blueprints);
    }

    private void ProcessNamespaces(List<FileBlueprint> files)
    {
        Dictionary<NamespaceBlueprint, FileBlueprint> fileMap = new();
        List<NamespaceBlueprint> rootNamespaces = new();

        // Collect root namespaces and map every namespace to its source file.
        foreach (var file in files)
        {
            foreach (var ns in file.Declarations.OfType<NamespaceBlueprint>())
            {
                rootNamespaces.Add(ns);
                MapNamespaceTree(ns, file, fileMap);
            }
        }

        // Unify root namespaces and replace the original declarations.
        foreach (var group in rootNamespaces.GroupBy(ns => ns.Name))
        {
            List<NamespaceBlueprint> declarations = group.ToList();

            if (declarations.Count == 1 &&
                !ContainsRepeatedChildNamespace(declarations[0]))
            {
                AddDeclarationSourceLocations(declarations[0], fileMap);
                continue;
            }

            NamespaceBlueprint unifiedNamespace =
                UnifyNamespaceGroup(declarations, fileMap);

            var affectedFiles = declarations
                .Select(ns => fileMap[ns])
                .Distinct()
                .ToList();

            foreach (var file in affectedFiles)
            {
                foreach (var ns in declarations.Where(
                             ns => ReferenceEquals(fileMap[ns], file)))
                {
                    file.RemoveDeclaration(ns);
                }

                file.AddDeclaration(unifiedNamespace);
            }
        }
    }

    private void AddDeclarationSourceLocations(
        NamespaceBlueprint namespaceBlueprint,
        Dictionary<NamespaceBlueprint, FileBlueprint> fileMap)
    {
        foreach (var declaration in namespaceBlueprint.Declarations)
        {
            if (declaration is NamespaceBlueprint childNamespace)
            {
                AddDeclarationSourceLocations(childNamespace, fileMap);
                continue;
            }

            SourceBlueprintLocation sourceLocation =
                CreateSourceLocation(fileMap[namespaceBlueprint], declaration);

            if (!namespaceBlueprint.SourceLocations.Contains(sourceLocation))
            {
                namespaceBlueprint.AddSourceLocation(sourceLocation);
            }
        }
    }

    private void MapNamespaceTree(
        NamespaceBlueprint namespaceBlueprint,
        FileBlueprint file,
        Dictionary<NamespaceBlueprint, FileBlueprint> fileMap)
    {
        fileMap[namespaceBlueprint] = file;

        foreach (var declaration in namespaceBlueprint.Declarations)
        {
            namespaceBlueprint.SetDeclarationFile(declaration, file);

            if (declaration is NamespaceBlueprint childNamespace)
            {
                MapNamespaceTree(childNamespace, file, fileMap);
            }
        }
    }

    private bool ContainsRepeatedChildNamespace(NamespaceBlueprint namespaceBlueprint)
    {
        var childNamespaces = namespaceBlueprint.Declarations
            .OfType<NamespaceBlueprint>()
            .ToList();

        return childNamespaces
            .GroupBy(child => child.Name)
            .Any(group =>
                group.Count() > 1 ||
                group.Any(ContainsRepeatedChildNamespace));
    }

    private NamespaceBlueprint UnifyNamespaceGroup(
        List<NamespaceBlueprint> declarations,
        Dictionary<NamespaceBlueprint, FileBlueprint> fileMap)
    {
        NamespaceBlueprint unifiedNamespace =
            new(declarations[0].Name)
            {
                Location = declarations[0].Location
            };

        List<NamespaceBlueprint> childNamespaces = new();

        foreach (var ns in declarations)
        {
            foreach (SourceBlueprintLocation sourceLocation in ns.SourceLocations)
            {
                unifiedNamespace.AddSourceLocation(sourceLocation);
            }

            unifiedNamespace.AddSourceLocation(
                CreateSourceLocation(fileMap[ns], ns));

            foreach (var declaration in ns.Declarations)
            {
                if (declaration is NamespaceBlueprint childNamespace)
                {
                    childNamespaces.Add(childNamespace);
                }
                else
                {
                    unifiedNamespace.AddDeclaration(declaration);
                    unifiedNamespace.SetDeclarationFile(
                        declaration,
                        fileMap[ns]);
                    unifiedNamespace.AddSourceLocation(
                        CreateSourceLocation(fileMap[ns], declaration));
                }
            }
        }

        // Recursively unify children before finishing the parent.
        foreach (var childGroup in childNamespaces.GroupBy(ns => ns.Name))
        {
            NamespaceBlueprint unifiedChild =
                UnifyNamespaceGroup(childGroup.ToList(), fileMap);

            unifiedNamespace.AddDeclaration(unifiedChild);
        }

        return unifiedNamespace;
    }

    private static SourceBlueprintLocation CreateSourceLocation(
        FileBlueprint file,
        Blueprint blueprint)
    {
        return new SourceBlueprintLocation(
            file,
            blueprint.Location.Span,
            blueprint.Location.StartLine,
            blueprint.Location.StartColumn,
            blueprint.Location.EndLine,
            blueprint.Location.EndColumn);
    }

    private void AddFileToSourceLocations(List<FileBlueprint> files)
    {
        foreach (var file in files)
        {
            Console.WriteLine($"Adding file to source locations: {file.FilePath}");
            RecursivelyAddFileToSourceLocations(file, file);
        }
    }

    private void RecursivelyAddFileToSourceLocations(
        Blueprint blueprint,
        FileBlueprint file)
    {
        if(blueprint is not FileBlueprint && blueprint is not NamespaceBlueprint)
        {
            blueprint.Location.File = file;
        }

        foreach (var child in blueprint.GetChildren())
        {
            RecursivelyAddFileToSourceLocations(child, file);
        }
    }

    private void AddParentInformation(List<FileBlueprint> files)
    {
        foreach (var file in files)
        {
            RecursivelyAddParentInformation(file, null);
        }
    }

    private void RecursivelyAddParentInformation(
        Blueprint blueprint,
        Blueprint? parent)
    {
        blueprint.Parent = parent;

        foreach (var child in blueprint.GetChildren())
        {
            RecursivelyAddParentInformation(child, blueprint);
        }
    }
}
