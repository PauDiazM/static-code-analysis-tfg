# Static Code Analysis - TFG

Static code analysis tool developed as part of a Bachelor's Thesis (TFG) in Computer Science at Universitat Autònoma de Barcelona.

## Overview

The project aims to design and implement a multi-language static code analysis tool capable of extracting and representing structural and dependency information from source code.

The tool is intended to support the analysis of different programming languages through a common abstraction layer.

## Project Status

🚧 Work in progress.

The architecture and supported programming languages are currently being defined.

## Parser Output

Parsers expose a shared `ParseResult` containing a `ParsedElement` tree and normalized parse diagnostics. Parser-specific libraries are used only inside their parser implementations; downstream analysis should consume the shared model rather than syntax nodes from a particular parser.

The C# parser uses Roslyn internally and maps its syntax tree to the common model. The console application currently prints that model as a development aid.

## Intermediate Representation

Property write accessors are exposed through `PropertyBlueprint.Setter`. Check their `AccessorKind` to distinguish `Set` from `Init`.
Throw expressions preserve their exception expression. Switch expressions preserve their input, ordered arms, optional guards and results. Arm patterns retain their source text and expose type and constant-expression references for the existing resolver; pattern variable bindings and property-pattern members are not resolved.

`Blueprint.PrintLabel()` and `TypeReference.PrintType()` return formatted strings without writing to the console.

## Dependency graph

The project graph contains one composite node per file. Composite nodes contain the nodes declared inside them; leaf nodes have no child graph. Dependency edges retain their original endpoints and are propagated from the source node's containing graph to each ancestor through the file graph. Their scope is internal or external relative to the file, and the project graph contains the external edges from all files. The Mermaid project overview summarizes these edges between files, while each file diagram displays its nested nodes and original edges.

Local variables have their own nodes and type dependencies. A direct object-creation initializer adds its constructor call and instantiated-type dependency to the variable; identical declared and instantiated type dependencies are represented once. Other initializer dependencies remain attributed to the enclosing callable or global statement.

After building the graph, the console application prompts for a blueprint type and node to analyze. Nodes are identified by their enclosing declarations and file name. The impact analyzer follows incoming dependencies with breadth-first search, producing a graph of directly and transitively affected nodes while preserving cycles and alternative paths. The console result prints direct impacts and transitive paths without repeating nodes within each path. Selecting a file analyzes dependencies targeting the file node itself, not an aggregate of its declarations.

## Repository Structure

```text
docs/       Project documentation and TFG tracking
src/        Source code
tests/      Automated tests
examples/   Example source code used for analysis
```

## Goals

* Support multiple programming languages.
* Provide a common abstraction for language-specific code structures.
* Extract structural and dependency information.
* Represent relationships between elements of a program.
* Enable further analysis such as dependency and impact analysis.
* Provide a basis for visualizing the extracted information via graphs.

## Author

Pau Díaz Martínez

Bachelor's Degree in Computer Science
Universitat Autònoma de Barcelona
