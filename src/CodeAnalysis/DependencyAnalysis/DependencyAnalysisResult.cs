using System.Collections.ObjectModel;

namespace CodeAnalysis.DependencyAnalysis.Graph;

public sealed class DependencyAnalysisResult
{
    public DependencyGraph ProjectGraph { get; }

    public IReadOnlyList<FileDependencyGraph> FileGraphs { get; }

    public IReadOnlyDictionary<string, FileDependencyGraph> FileGraphsByPath { get; }

    public DependencyAnalysisResult(
        DependencyGraph projectGraph,
        IEnumerable<FileDependencyGraph> fileGraphs)
    {
        ArgumentNullException.ThrowIfNull(projectGraph);
        ArgumentNullException.ThrowIfNull(fileGraphs);

        List<FileDependencyGraph> entries = fileGraphs.ToList();
        Dictionary<string, FileDependencyGraph> fileGraphsByPath =
            new(OperatingSystem.IsWindows()
                ? StringComparer.OrdinalIgnoreCase
                : StringComparer.Ordinal);

        foreach (FileDependencyGraph entry in entries)
        {
            string path = Path.GetFullPath(entry.File.FilePath);
            if (!fileGraphsByPath.TryAdd(path, entry))
            {
                throw new ArgumentException(
                    $"A dependency graph for '{path}' already exists.",
                    nameof(fileGraphs));
            }
        }

        ProjectGraph = projectGraph;
        FileGraphs = entries.AsReadOnly();
        FileGraphsByPath = new ReadOnlyDictionary<string, FileDependencyGraph>(
            fileGraphsByPath);
    }
}
