using System.Collections.ObjectModel;

namespace CodeAnalysis.DependencyAnalysis.Graph;

public sealed class DependencyAnalysisResult
{
    public DependencyGraph ProjectGraph { get; }

    public DependencyAnalysisResult(DependencyGraph projectGraph)
    {
        ArgumentNullException.ThrowIfNull(projectGraph);
        ProjectGraph = projectGraph;
    }
}
