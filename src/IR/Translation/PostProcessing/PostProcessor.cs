
using IR.Blueprints.Organization;
using IR.Blueprints.Location;

namespace IR.Translation.PostProcessing;

public class PostProcessor
{
    public void Process(List<FileBlueprint> blueprints)
    {
        ProcessNamespaces(blueprints);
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

    private void MapNamespaceTree(
        NamespaceBlueprint namespaceBlueprint,
        FileBlueprint file,
        Dictionary<NamespaceBlueprint, FileBlueprint> fileMap)
    {
        fileMap[namespaceBlueprint] = file;

        foreach (var child in namespaceBlueprint.Declarations
                     .OfType<NamespaceBlueprint>())
        {
            MapNamespaceTree(child, file, fileMap);
        }
    }

    private NamespaceBlueprint UnifyNamespaceGroup(
        List<NamespaceBlueprint> declarations,
        Dictionary<NamespaceBlueprint, FileBlueprint> fileMap)
    {
        NamespaceBlueprint unifiedNamespace =
            new(declarations[0].Name);

        List<NamespaceBlueprint> childNamespaces = new();

        foreach (var ns in declarations)
        {

            foreach (var declaration in ns.Declarations)
            {
                if (declaration is NamespaceBlueprint childNamespace)
                {
                    childNamespaces.Add(childNamespace);
                }
                else
                {
                    unifiedNamespace.AddDeclaration(declaration);
                    unifiedNamespace.AddSourceLocation(new SourceBlueprintLocation(
                        fileMap[ns],
                        declaration.Location.Span,
                        declaration.Location.StartLine,
                        declaration.Location.StartColumn,
                        declaration.Location.EndLine,
                        declaration.Location.EndColumn));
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
}
