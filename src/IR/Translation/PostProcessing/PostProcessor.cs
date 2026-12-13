using IR.Blueprints;
using IR.Blueprints.Organization;

namespace IR.Translation.PostProcessing;

public class PostProcessor
{
    public void Process(List<FileBlueprint> files)
    {
        ArgumentNullException.ThrowIfNull(files);

        ProcessNamespaces(files);
        AddFileToSourceLocations(files);
        AddParentInformation(files);
    }

    private static void ProcessNamespaces(List<FileBlueprint> files)
    {
        List<PartialNamespaceBlueprint> roots = [];

        foreach (FileBlueprint file in files)
        {
            foreach (PartialNamespaceBlueprint root in
                     file.Declarations.OfType<PartialNamespaceBlueprint>())
            {
                roots.Add(root);
            }
        }

        foreach (IGrouping<string, PartialNamespaceBlueprint> group in
                 roots.GroupBy(root => root.Name))
        {
            List<PartialNamespaceBlueprint> partials = group.ToList();
            UnifiedNamespaceBlueprint unified =
                new(group.Key) { Location = partials[0].Location };

            foreach (PartialNamespaceBlueprint partial in partials)
            {
                unified.AddPartialNamespace(partial);
            }

            ProcessNestedNamespaces(partials);
        }
    }

    private static void ProcessNestedNamespaces(
        IReadOnlyList<PartialNamespaceBlueprint> parents)
    {
        foreach (IGrouping<string, PartialNamespaceBlueprint> group in
                 parents
                     .SelectMany(parent => parent.Declarations)
                     .OfType<PartialNamespaceBlueprint>()
                     .GroupBy(child => child.Name))
        {
            List<PartialNamespaceBlueprint> childPartials = group.ToList();
            UnifiedNamespaceBlueprint childUnified =
                new(group.Key) { Location = childPartials[0].Location };

            foreach (PartialNamespaceBlueprint childPartial in childPartials)
            {
                childUnified.AddPartialNamespace(childPartial);
            }

            ProcessNestedNamespaces(childPartials);
        }
    }

    private static void AddFileToSourceLocations(List<FileBlueprint> files)
    {
        foreach (FileBlueprint file in files)
        {
            RecursivelyAddFileToSourceLocations(file, file);
        }
    }

    private static void RecursivelyAddFileToSourceLocations(
        Blueprint blueprint,
        FileBlueprint file)
    {
        if (blueprint is not FileBlueprint &&
            blueprint is not UnifiedNamespaceBlueprint)
        {
            blueprint.Location.File = file;
        }

        foreach (Blueprint child in blueprint.GetChildren())
        {
            RecursivelyAddFileToSourceLocations(child, file);
        }
    }

    private static void AddParentInformation(List<FileBlueprint> files)
    {
        foreach (FileBlueprint file in files)
        {
            RecursivelyAddParentInformation(file, null);
        }
    }

    private static void RecursivelyAddParentInformation(
        Blueprint blueprint,
        Blueprint? parent)
    {
        if (blueprint is PartialNamespaceBlueprint partialNamespace)
        {
            if (partialNamespace.UnifiedNamespace is not null)
            {
                partialNamespace.UnifiedNamespace.Parent = parent;
                blueprint.Parent = partialNamespace.UnifiedNamespace;
            }
            else
            {
                blueprint.Parent = parent;
            }
        }
        else
        {
            blueprint.Parent = parent;
        }

        foreach (Blueprint child in blueprint.GetChildren())
        {
            RecursivelyAddParentInformation(child, blueprint);
        }
    }
}
