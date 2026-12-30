using Factories;
using Parsers;
using Presentation;
using Translation;
using CodeAnalysis.DependencyAnalysis.Graph;
using IR.Blueprints.Organization;
using IR.ReferenceResolution;
using IR.Translation.PostProcessing;
using CodeAnalysis.ImpactAnalysis;

string examplesDirectory = Path.GetFullPath(
    Path.Combine(AppContext.BaseDirectory, "../../../../code_samples/examples"));

List<string> filepaths = Directory
    .GetFiles(examplesDirectory, "*.cs", SearchOption.AllDirectories)
    .ToList();

filepaths.Add("/home/paudiaz/Documents/repos/static-code-analysis-tfg/src/Program.cs");

if (filepaths.Count == 0)
{
    Console.WriteLine("No C# example files found.");
    return;
}

Console.WriteLine("Available C# example files:");

for (int i = 0; i < filepaths.Count; i++)
{
    Console.WriteLine($"{i} - {Path.GetFileName(filepaths[i])}");
}

Console.Write("Enter file indexes separated by commas, or 'all': ");
string? selection = Console.ReadLine()?.Trim();

List<int> selectedIndexes = [];

if (string.Equals(selection, "all", StringComparison.OrdinalIgnoreCase))
{
    selectedIndexes.AddRange(Enumerable.Range(0, filepaths.Count));
}
else if (!string.IsNullOrWhiteSpace(selection))
{
    foreach (string token in selection.Split(','))
    {
        if (!int.TryParse(token.Trim(), out int index) ||
            index < 0 ||
            index >= filepaths.Count)
        {
            Console.WriteLine($"Invalid file index: '{token.Trim()}'.");
            return;
        }

        if (!selectedIndexes.Contains(index))
        {
            selectedIndexes.Add(index);
        }
    }
}

if (selectedIndexes.Count == 0)
{
    Console.WriteLine("Select at least one valid file index.");
    return;
}

ParserFactory factory = new();
List<FileBlueprint> files = [];

foreach (int index in selectedIndexes)
{
    string filepath = filepaths[index];
    ParseResult result = factory.Create(filepath).Parse();

    Console.WriteLine($"\n=== PARSED RESULT: {Path.GetFileName(filepath)} ===");
    new ParseResultConsolePrinter().Print(result);

    FileBlueprint file = new ParsedResultTranslator().Translate(result);
    files.Add(file);
}

new PostProcessor().Process(files);
new ReferenceResolver().Resolve(files);

foreach (FileBlueprint file in files)
{
    Console.WriteLine($"\n=== IR: {file.Name} ===");
    new FileBlueprintConsolePrinter().Print(file);
}

DependencyAnalysisResult analysis = new DependencyGraphBuilder()
    .BuildDependencyAnalysis(files);
string graphPath = Path.GetFullPath(
    Path.Combine(examplesDirectory, "..", "..", "dependency-graph.md"));
File.WriteAllText(
    graphPath,
    new DependencyGraphMermaidExporter().Export(analysis));

Console.WriteLine($"\nDependency graphs exported to: {graphPath}");
Console.WriteLine("Open the Markdown preview to view the diagrams.");

ImpactAnalyzer impactAnalyzer = new(analysis.ProjectGraph.Graph);
ImpactAnalysisResult impactResult = impactAnalyzer.AnalyzeImpact();
impactResult.PrintImpactAnalysisResult();
