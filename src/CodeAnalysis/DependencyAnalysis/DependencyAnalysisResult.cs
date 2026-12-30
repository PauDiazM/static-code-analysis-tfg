namespace CodeAnalysis.DependencyAnalysis.Graph;

public sealed class DependencyAnalysisResult
{
    public ProjectDependencyGraph ProjectGraph { get; }

    public DependencyAnalysisResult(ProjectDependencyGraph projectGraph)
    {
        ArgumentNullException.ThrowIfNull(projectGraph);
        ProjectGraph = projectGraph;
    }
}
