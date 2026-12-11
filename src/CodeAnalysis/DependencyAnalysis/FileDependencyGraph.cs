using IR.Blueprints.Organization;

namespace CodeAnalysis.DependencyAnalysis.Graph;

public sealed record FileDependencyGraph(
    FileBlueprint File,
    DependencyGraph Graph);
