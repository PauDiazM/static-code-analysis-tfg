# Benchmarking

Run the benchmark with one or more source directories:

```bash
dotnet run --project benchmarking/Benchmarking.csproj -- \
  /path/to/repository \
  --output benchmark-results
```

Each source file gets a folder matching its relative path without the `.cs`
extension. For example, `src/Models/User.cs` produces:

```text
benchmark-results/src/Models/User/
  blueprints.txt
  relationships.md
  unsupported.txt

benchmark-results/roslyn/src/Models/User/
  blueprints.txt
  relationships.md
  unsupported.txt
```

The folders under `roslyn/` contain the baseline generated with Roslyn.
