using System.Text;
using CodeAnalysis.DependencyAnalysis.Graph;
using Factories;
using IR.Blueprints;
using IR.Blueprints.Callables;
using IR.Blueprints.Members;
using IR.Blueprints.Organization;
using IR.Blueprints.Types;
using IR.Blueprints.Variables;
using IR.ReferenceResolution;
using IR.Translation.PostProcessing;
using Parsers;
using Presentation;
using Translation;

if (args.Length == 0)
{
    Console.WriteLine("Usage: dotnet run --project benchmarking -- <source-directory> [<source-directory>...] [--output <directory>]");
    return;
}

int outputArgumentIndex = Array.FindIndex(args, value => value == "--output");
string outputDirectory = outputArgumentIndex >= 0 &&
                         outputArgumentIndex + 1 < args.Length
    ? Path.GetFullPath(args[outputArgumentIndex + 1])
    : Path.GetFullPath("benchmark-results");

string workspaceDirectory = Path.TrimEndingDirectorySeparator(
    Path.GetFullPath(Directory.GetCurrentDirectory()));
string cleanOutputDirectory = Path.TrimEndingDirectorySeparator(outputDirectory);

if (cleanOutputDirectory == Path.GetPathRoot(cleanOutputDirectory) ||
    cleanOutputDirectory == workspaceDirectory)
{
    Console.WriteLine("Refusing to clean the filesystem root or workspace directory.");
    return;
}

if (Directory.Exists(outputDirectory))
{
    Directory.Delete(outputDirectory, recursive: true);
}

List<string> sourceDirectories = args
    .Take(outputArgumentIndex >= 0 ? outputArgumentIndex : args.Length)
    .Select(Path.GetFullPath)
    .ToList();

Directory.CreateDirectory(outputDirectory);

List<(string SourceFile, string RelativePath)> sourceFiles = sourceDirectories
    .SelectMany(directory => Directory
        .GetFiles(directory, "*.cs", SearchOption.AllDirectories)
        .Where(path =>
            !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") &&
            !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") &&
            !path.Contains($"{Path.DirectorySeparatorChar}.git{Path.DirectorySeparatorChar}"))
        .Select(path => (
            SourceFile: path,
            RelativePath: Path.GetRelativePath(directory, path))))
    .DistinctBy(item => item.SourceFile, StringComparer.Ordinal)
    .ToList();

Benchmarking.RoslynBaseline.Export(outputDirectory, sourceFiles);

ParserFactory parserFactory = new();
List<FileBlueprint> files = [];
List<string> translationErrors = [];
foreach ((string sourceFile, _) in sourceFiles)
{
    try
    {
        ParseResult parseResult = parserFactory.Create(sourceFile).Parse();
        files.Add(new ParsedResultTranslator().Translate(parseResult));
    }
    catch (Exception exception)
    {
        string parsedElementContext =
            exception.InnerException is null
                ? string.Empty
                : $" | Inner: {exception.InnerException.GetType().Name}";
        if (exception.InnerException is not null &&
            !string.IsNullOrWhiteSpace(exception.InnerException.Message))
        {
            parsedElementContext +=
                $" | {exception.InnerException.Message}";
        }
        translationErrors.Add(
            $"{sourceFile}: {exception.GetType().Name}: {exception.Message}{parsedElementContext}");
    }
}

if (files.Count > 0)
{
    new PostProcessor().Process(files);
    new ReferenceResolver().Resolve(files);
}

DependencyAnalysisResult? analysis = files.Count > 0
    ? new DependencyGraphBuilder().BuildDependencyAnalysis(files)
    : null;

foreach ((string sourceFile, string relativePath) in sourceFiles)
{
    FileBlueprint? file = files.FirstOrDefault(candidate =>
        Path.GetFullPath(candidate.FilePath) == Path.GetFullPath(sourceFile));

    if (file is null)
        continue;

    string fileDirectory = relativePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
        ? relativePath[..^3]
        : relativePath;
    string outputFileDirectory = Path.Combine(outputDirectory, fileDirectory);
    Directory.CreateDirectory(outputFileDirectory);

    StringWriter blueprintWriter = new();
    TextWriter originalOutput = Console.Out;
    try
    {
        Console.SetOut(blueprintWriter);
        new FileBlueprintConsolePrinter().Print(file);
    }
    finally
    {
        Console.SetOut(originalOutput);
    }

    StringBuilder unsupported = new();
    foreach (UnknownElement unknown in file.UnsupportedElements)
    {
        unsupported.AppendLine(
            $"{unknown.Location.StartLine}:{unknown.Location.StartColumn} " +
            $"{unknown.NodeKind}: {unknown.Content}");
    }

    FileDependencyGraph? fileGraph = analysis?.FileGraphs
        .FirstOrDefault(graph => ReferenceEquals(graph.File, file));

    File.WriteAllText(
        Path.Combine(outputFileDirectory, "blueprints.txt"),
        blueprintWriter.ToString());
    File.WriteAllText(
        Path.Combine(outputFileDirectory, "unsupported.txt"),
        unsupported.ToString());

    if (fileGraph is not null)
    {
        List<string> edges = ["from_kind,from,to_kind,to,relation,scope"];
        foreach (DependencyEdge edge in fileGraph.Graph.Edges)
        {
            edges.Add(string.Join(
                ",",
                EscapeCsv(DescribeNode(edge.From.Blueprint)),
                EscapeCsv(GetNodeName(edge.From.Blueprint)),
                EscapeCsv(DescribeNode(edge.To.Blueprint)),
                EscapeCsv(GetNodeName(edge.To.Blueprint)),
                EscapeCsv(edge.Type.ToString()),
                EscapeCsv(edge.Scope.ToString())));
        }

        File.WriteAllText(
            Path.Combine(outputFileDirectory, "edges.csv"),
            string.Join(Environment.NewLine, edges) + Environment.NewLine);
    }
}

if (translationErrors.Count > 0)
{
    File.WriteAllText(
        Path.Combine(outputDirectory, "translation-errors.txt"),
        string.Join(Environment.NewLine, translationErrors));
}

Console.WriteLine($"Benchmark files written to: {outputDirectory}");

static string DescribeNode(Blueprint blueprint) =>
    blueprint switch
    {
        FileBlueprint => "File",
        CompoundTypeBlueprint => "Type",
        MethodBlueprint => "Method",
        ConstructorBlueprint => "Constructor",
        DestructorBlueprint => "Destructor",
        FunctionBlueprint => "Function",
        FieldBlueprint => "Field",
        PropertyBlueprint => "Property",
        ParameterBlueprint => "Parameter",
        PartialNamespaceBlueprint => "Namespace",
        ImportBlueprint => "Import",
        _ => blueprint.GetType().Name
    };

static string GetNodeName(Blueprint blueprint) =>
    blueprint switch
    {
        NamedBlueprint named => named.Name,
        FileBlueprint file => file.FileName,
        _ => blueprint.GetType().Name
    };

static string EscapeCsv(string value) =>
    value.Contains(',') ||
    value.Contains('"') ||
    value.Contains('\r') ||
    value.Contains('\n')
        ? "\"" + value.Replace("\"", "\"\"") + "\""
        : value;
