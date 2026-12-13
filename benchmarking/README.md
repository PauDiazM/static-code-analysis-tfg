# Benchmarking

Run the benchmark with one or more source directories belonging to the same
restored C# project:

```bash
dotnet run --project benchmarking/Benchmarking.csproj -- \
  src \
  --project src/src.csproj \
  --output benchmark-results
```

The benchmark loads the selected `.csproj` with MSBuild to use its actual
references, generated global usings, compiler options and project references.
The installed .NET SDK and the project's restored dependencies are required.
`--project` can be omitted when exactly one project is found in the source
directories or their nearest project-containing ancestors. If project discovery
is ambiguous, specify `--project` explicitly. Each selected `.cs` file must be
included in that project; files excluded by project configuration cause an
error. For multi-target projects, MSBuild selects the target framework loaded by
the workspace.

The output directory is replaced on each run. It must not overlap a source
directory or contain the workspace or project file.

Each source file gets a folder matching its relative path without the `.cs`
extension. For example, `src/Models/User.cs` produces:

```text
benchmark-results/src/Models/User/
  blueprints.txt
  edges.csv
  unsupported.txt

benchmark-results/roslyn/src/Models/User/
  blueprints.txt
  relationships.md
  unsupported.txt
```

The folders under `roslyn/` contain the baseline generated with Roslyn.
`roslyn/project-diagnostics.txt` contains compilation diagnostics that are not
associated with an exported source file, including diagnostics in generated
files.

Unsupported elements encountered during translation are recorded in the
file's `unsupported.txt`; unsupported expressions, statements and types also
remain as placeholders in the intermediate representation. Other supported parts of
the file can therefore still be analyzed. The placeholders do not represent
the contents or dependencies of the unsupported construct. Unexpected
translation failures are still reported in `translation-errors.txt`.
