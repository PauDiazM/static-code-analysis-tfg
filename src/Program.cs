using Factories;
using Parsers;
using Presentation;
using Translation;
using IR.Blueprints.Organization;
using IR.ReferenceResolution;
using IR.Translation.PostProcessing;

string examplesDirectory = Path.GetFullPath(
    Path.Combine(AppContext.BaseDirectory, "../../../../code_samples/examples"));

List<string> filepaths = Directory
    .GetFiles(examplesDirectory, "*.cs", SearchOption.AllDirectories)
    .ToList();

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

Console.Write("Enter the number of the file you want to parse: ");

if (!int.TryParse(Console.ReadLine(), out int choice) ||
    choice < 0 ||
    choice >= filepaths.Count)
{
    Console.WriteLine("Invalid file selection.");
    return;
}

string filepath = filepaths[choice];

ParserFactory factory = new();
IParser parser = factory.Create(filepath);
ParseResult result = parser.Parse();

Console.WriteLine("\n=== PARSED RESULT ===");
new ParseResultConsolePrinter().Print(result);

ParsedResultTranslator translator = new();
FileBlueprint file = translator.Translate(result);

new PostProcessor().Process([file]);

ReferenceResolver resolver = new();
resolver.Resolve(new List<FileBlueprint> { file });

Console.WriteLine("\n=== IR ===");
new FileBlueprintConsolePrinter().Print(file);