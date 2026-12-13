using Factories.Languages;
using IR.Blueprints;
using IR.Blueprints.Callables;
using IR.Blueprints.Expressions;
using IR.Blueprints.Members;
using IR.Blueprints.Organization;
using IR.Blueprints.References;
using IR.Blueprints.Statements;
using IR.Blueprints.Types;
using IR.Blueprints.Variables;

namespace IR.ReferenceResolution;

public class ReferenceResolver
{
    private readonly SymbolTable _symbolTable = new();

    public void Resolve(IEnumerable<FileBlueprint> files)
    {

        _symbolTable.Clear();

        var fileList = files.ToList();

        // First pass: index declarations.
        foreach (var file in fileList)
            IndexGlobalDeclarations(file);

        // Second pass: resolve references.
        foreach (var file in fileList)
            ResolveFile(file);
    }

    private void IndexGlobalDeclarations(FileBlueprint file)
    {
        foreach (var declaration in file.Declarations)
        {
            IndexDeclaration(file.LanguageId, declaration, "GLOBAL");
        }
    }

    private void IndexDeclaration(
        Language language,
        Blueprint declaration,
        string scope,
        UnifiedNamespaceBlueprint? @namespace = null,
        SymbolTable? symbolTable = null)
    {
        if(!DetermineAccessibility(declaration, scope))
        {
            return;
        }
        switch (declaration)
        {
            case UnifiedNamespaceBlueprint unifiedNamespace:
                IndexNamespace(language, unifiedNamespace);
                break;

            case PartialNamespaceBlueprint partialNamespace:
                UnifiedNamespaceBlueprint? namespaceContext =
                    partialNamespace.UnifiedNamespace ?? @namespace;

                if (namespaceContext is not null)
                {
                    _symbolTable.TryAdd(
                        new SymbolKey(
                            GetQualifiedNamespacePath(namespaceContext),
                            language),
                        namespaceContext);
                }

                foreach (Blueprint child in partialNamespace.Declarations)
                {
                    IndexDeclaration(
                        language,
                        child,
                        scope,
                        namespaceContext,
                        symbolTable);
                }
                break;

            case NamedBlueprint namedBlueprint:
                var key = new SymbolKey(
                    namedBlueprint.Name,
                    language,
                    @namespace is null
                        ? null
                        : GetQualifiedNamespacePath(@namespace));
                if(scope.ToLower() == "global")
                    _symbolTable.TryAdd(key, declaration);
                else if(symbolTable != null)
                    symbolTable.TryAdd(key, declaration);
                break;
        }
    }

    private void IndexNamespace(Language language,
        UnifiedNamespaceBlueprint namespaceBlueprint)
    {   
        var key = new SymbolKey(
            GetQualifiedNamespacePath(namespaceBlueprint),
            language);
        _symbolTable.TryAdd(key, namespaceBlueprint);
        
        foreach (PartialNamespaceBlueprint partial in namespaceBlueprint.PartialNamespaces)
        {
            foreach (Blueprint declaration in partial.Declarations)
            {
                IndexDeclaration(language, declaration, "GLOBAL", namespaceBlueprint);
            }
        }
    }

    private bool DetermineAccessibility(Blueprint declaration, string scope)
    {
        if(scope.ToLower() == "GLOBAL")
        {
         return declaration is not CompoundTypeBlueprint compoundType ||
           !compoundType.Characteristics.HasFlag(
               CompoundTypeCharacteristics.File);   
        }

        return true;
    }

    private SymbolTable IndexLocalDeclarations(FileBlueprint file)
    {
        SymbolTable localTable = new();
        foreach (var declaration in file.Declarations)
        {
            IndexDeclaration(file.LanguageId, declaration, 
                "LOCAL", null, localTable);
        }

        return localTable;
    }

    private void ResolveFile(FileBlueprint file)
    {
        SymbolTable localTable = IndexLocalDeclarations(file);
        TraverseChildren(file, blueprint => 
            ResolveBlueprint(blueprint, localTable));
        TraverseChildrenPostOrder(file, blueprint =>
        {
            if (blueprint is ExpressionBlueprint expression)
            {
                ResolveExpressionReferences(expression, localTable);
            }
        });
    }

    private void TraverseChildren(
        Blueprint blueprint,
        Action<Blueprint> action)
    {
        foreach (var child in blueprint.GetChildren())
        {   
            action(child);
            TraverseChildren(child, action);
        }
    }

    private void TraverseChildrenPostOrder(
        Blueprint blueprint,
        Action<Blueprint> action)
    {
        foreach (var child in blueprint.GetChildren())
        {
            TraverseChildrenPostOrder(child, action);
        }

        action(blueprint);
    }

    private void ResolveBlueprint(Blueprint blueprint, 
        SymbolTable localTable)
    {
        switch(blueprint)
        {
            case CompoundTypeBlueprint compoundTypeBlueprint:
                ResolveCompoundTypeBlueprint(compoundTypeBlueprint, localTable);
                break;
            case ArrayTypeBlueprint arrayTypeBlueprint:
                ResolveArrayTypeBlueprint(arrayTypeBlueprint, localTable);
                break;
            case VariableBlueprint variableBlueprint:
                ResolveVariableBlueprint(variableBlueprint, localTable);
                break;
            case PropertyBlueprint propertyBlueprint:
                ResolveReference(
                    propertyBlueprint.Type,
                    localTable,
                    typeof(CompoundTypeBlueprint),
                    propertyBlueprint);
                break;
            case CallableBlueprint callableBlueprint:
                ResolveCallableBlueprint(callableBlueprint, localTable);
                break;
            case TryStatementBlueprint tryStatementBlueprint:
                ResolveTryStatementBlueprint(tryStatementBlueprint, localTable);
                break;
            case SwitchExpressionArmBlueprint switchArm:
                foreach (TypeReference patternType in switchArm.PatternTypes)
                {
                    ResolveReference(patternType, localTable, typeof(CompoundTypeBlueprint), switchArm);
                }
                break;
            case ImportBlueprint importBlueprint:
                ResolveImportBlueprint(importBlueprint);
                break;
            case ExpressionBlueprint expressionBlueprint:
                ResolveExpressionBlueprint(expressionBlueprint, localTable);
                break;
        }
    }

    private void ResolveCompoundTypeBlueprint(
        CompoundTypeBlueprint blueprint,
        SymbolTable localTable)
    {
        foreach(var reference in blueprint.ImplementedInterfaces)
        {
            ResolveReference(reference, localTable, typeof(CompoundTypeBlueprint), blueprint);
        }

        foreach(var baseTypes in blueprint.BaseTypes)
        {
            ResolveReference(baseTypes, localTable, typeof(CompoundTypeBlueprint), blueprint);
        }
    }

    private void ResolveArrayTypeBlueprint(
        ArrayTypeBlueprint blueprint,
        SymbolTable localTable)
    {   
        ResolveReference(blueprint.ElementType, localTable, typeof(CompoundTypeBlueprint), blueprint);
    }

    private void ResolveVariableBlueprint(
        VariableBlueprint blueprint,
        SymbolTable localTable)
    {
        ResolveReference(blueprint.Type, localTable, typeof(CompoundTypeBlueprint), blueprint);
    }

    private void ResolveCallableBlueprint(
        CallableBlueprint blueprint,
        SymbolTable localTable)
    {
        ResolveReference(blueprint.ReturnType, localTable, typeof(CompoundTypeBlueprint), blueprint);
    }

    private void ResolveTryStatementBlueprint(
        TryStatementBlueprint blueprint,
        SymbolTable localTable)
    {
        foreach (CatchClauseBlueprint catchClause in blueprint.Catches)
        {
            if (catchClause.ExceptionType is not null)
            {
                ResolveReference(
                    catchClause.ExceptionType,
                    localTable,
                    typeof(CompoundTypeBlueprint),
                    blueprint);
            }
        }
    }

    private void ResolveImportBlueprint(
        ImportBlueprint blueprint)
    {
        blueprint.Declaration = ResolveImport(
            blueprint.ImportedName,
            typeof(UnifiedNamespaceBlueprint));
    }

    private void ResolveExpressionBlueprint(
        ExpressionBlueprint blueprint,
        SymbolTable localTable)
    {
        if (blueprint.ResultType is not null)
        {
            ResolveReference(
                blueprint.ResultType,
                localTable,
                typeof(CompoundTypeBlueprint),
                blueprint);
        }
    }

    private void ResolveExpressionReferences(
        ExpressionBlueprint blueprint,
        SymbolTable localTable)
    {
        switch (blueprint)
        {
            case IdentifierExpressionBlueprint identifier:
                ResolveIdentifierExpression(identifier, localTable);
                break;
            case MemberAccessExpressionBlueprint memberAccess:
                ResolveMemberAccessExpression(memberAccess);
                break;
            case InvocationExpressionBlueprint invocation:
                ResolveInvocationExpression(invocation);
                break;
            case ObjectCreationExpressionBlueprint objectCreation:
                ResolveObjectCreationExpression(objectCreation);
                break;
        }
    }

    private void ResolveIdentifierExpression(
        IdentifierExpressionBlueprint blueprint,
        SymbolTable localTable)
    {
        Blueprint? declaration = ResolveVisibleVariable(blueprint)
            ?? ResolveCurrentTypeMember(
                blueprint.Identifier,
                blueprint,
                GetInvocationArguments(blueprint))
            ?? ResolveNamedDeclaration(
                blueprint.Identifier,
                blueprint,
                localTable);

        if (declaration is null && blueprint.Identifier == "this")
        {
            declaration = GetParentCompoundType(blueprint);
        }
        else if (declaration is null && blueprint.Identifier == "base")
        {
            declaration = GetParentCompoundType(blueprint)?.BaseTypes
                .Select(GetResolvedType)
                .FirstOrDefault(type => type is not null);
        }

        if (declaration is null)
        {
            return;
        }

        blueprint.Declaration = declaration;
        blueprint.ResultType = GetDeclarationType(declaration);
    }

    private void ResolveMemberAccessExpression(
        MemberAccessExpressionBlueprint blueprint)
    {
        if (blueprint.ParentExpression is null)
        {
            return;
        }

        CompoundTypeBlueprint? receiverType =
            GetExpressionType(blueprint.ParentExpression);
        if (receiverType is null)
        {
            return;
        }

        IEnumerable<Blueprint> members = FindMembers(receiverType, blueprint.Name);
        IReadOnlyList<ExpressionBlueprint>? arguments =
            GetInvocationArguments(blueprint);

        Blueprint? declaration = arguments is not null
            ? SelectCallable(members.OfType<CallableBlueprint>(), arguments)
            : members.FirstOrDefault(member =>
                member is VariableBlueprint or PropertyBlueprint)
                ?? members.OfType<CallableBlueprint>().FirstOrDefault();

        if (declaration is not null)
        {
            blueprint.SetDeclaration(declaration);
        }
    }

    private void ResolveInvocationExpression(
        InvocationExpressionBlueprint blueprint)
    {
        if (blueprint.Target is null)
        {
            return;
        }

        CallableBlueprint? callable = blueprint.Target switch
        {
            IdentifierExpressionBlueprint identifier =>
                identifier.Declaration as CallableBlueprint,
            MemberAccessExpressionBlueprint memberAccess =>
                memberAccess.Declaration as CallableBlueprint,
            _ => null
        };

        if (callable is not null)
        {
            blueprint.Callable = callable;
            blueprint.ResultType = callable.ReturnType;
        }
    }

    private void ResolveObjectCreationExpression(
        ObjectCreationExpressionBlueprint blueprint)
    {
        CompoundTypeBlueprint? type =
            GetResolvedType(blueprint.InstantiatedType);
        if (type is null)
        {
            return;
        }

        blueprint.Constructor = SelectCallable(
            type.Constructors,
            blueprint.Arguments);
    }

    private Blueprint? ResolveVisibleVariable(
        IdentifierExpressionBlueprint identifier)
    {
        Blueprint current = identifier;
        while (current.Parent is Blueprint parent)
        {
            if (parent is VariableDeclarationStatementBlueprint declaration)
            {
                if (current is not LocalVariableBlueprint variable)
                {
                    throw new InvalidOperationException(
                        "A variable declaration statement must contain local variables.");
                }

                int variableIndex = IndexOfVariable(declaration, variable);
                if (variableIndex < 0)
                {
                    throw new InvalidOperationException(
                        "The local variable is missing from its parent declaration statement.");
                }

                for (int index = variableIndex - 1; index >= 0; index--)
                {
                    if (declaration.Variables[index].Name == identifier.Identifier)
                    {
                        return declaration.Variables[index];
                    }
                }
            }
            else if (parent is BlockStatementBlueprint block)
            {
                if (current is not StatementBlueprint statement)
                {
                    throw new InvalidOperationException(
                        "A block statement must contain statement blueprints.");
                }

                int statementIndex = IndexOfStatement(block, statement);
                if (statementIndex < 0)
                {
                    throw new InvalidOperationException(
                        "The statement is missing from its parent block.");
                }

                for (int index = statementIndex - 1; index >= 0; index--)
                {
                    if (block.Statements[index] is VariableDeclarationStatementBlueprint variables)
                    {
                        LocalVariableBlueprint? match = variables.Variables
                            .LastOrDefault(variable => variable.Name == identifier.Identifier);
                        if (match is not null)
                        {
                            return match;
                        }
                    }
                }
            }
            else if (parent is LoopStatementBlueprint loop)
            {
                StatementBlueprint? currentInitialization =
                    current as StatementBlueprint;
                int initializationIndex = loop.Initializations.Count;
                bool isInitialization = false;
                if (currentInitialization is not null &&
                    loop.Initializations.Contains(currentInitialization))
                {
                    isInitialization = true;
                    initializationIndex = IndexOfInitialization(
                        loop,
                        currentInitialization);
                    if (initializationIndex < 0)
                    {
                        throw new InvalidOperationException(
                            "The initialization statement is missing from its parent loop.");
                    }
                }

                bool isBeforeIterationVariable =
                    isInitialization ||
                    ReferenceEquals(current, loop.IterationSource);

                if (!isBeforeIterationVariable &&
                    loop.IterationVariable?.Name == identifier.Identifier)
                {
                    return loop.IterationVariable;
                }

                for (int index = initializationIndex - 1; index >= 0; index--)
                {
                    if (loop.Initializations[index] is VariableDeclarationStatementBlueprint variables)
                    {
                        LocalVariableBlueprint? match = variables.Variables
                            .LastOrDefault(variable => variable.Name == identifier.Identifier);
                        if (match is not null)
                        {
                            return match;
                        }
                    }
                }
            }
            else if (parent is FileBlueprint file)
            {
                StatementBlueprint? currentStatement =
                    current as StatementBlueprint;
                int statementIndex = currentStatement is null
                    ? file.GlobalStatements.Count
                    : IndexOfGlobalStatement(file, currentStatement);

                if (statementIndex < 0)
                {
                    throw new InvalidOperationException(
                        "The global statement is missing from its parent file.");
                }

                for (int index = statementIndex - 1; index >= 0; index--)
                {
                    if (file.GlobalStatements[index]
                        is VariableDeclarationStatementBlueprint variables)
                    {
                        LocalVariableBlueprint? match = variables.Variables
                            .LastOrDefault(variable => variable.Name == identifier.Identifier);
                        if (match is not null)
                        {
                            return match;
                        }
                    }
                }
            }
            else if (parent is CallableBlueprint callable)
            {
                return callable.Parameters
                    .FirstOrDefault(parameter => parameter.Name == identifier.Identifier);
            }

            current = parent;
        }

        return null;
    }

    private static int IndexOfGlobalStatement(
        FileBlueprint file,
        StatementBlueprint statement)
    {
        for (int index = 0;
             index < file.GlobalStatements.Count;
             index++)
        {
            if (ReferenceEquals(file.GlobalStatements[index], statement))
            {
                return index;
            }
        }

        return -1;
    }

    private static int IndexOfStatement(
        BlockStatementBlueprint block,
        StatementBlueprint statement)
    {
        for (int index = 0; index < block.Statements.Count; index++)
        {
            if (ReferenceEquals(block.Statements[index], statement))
            {
                return index;
            }
        }

        return -1;
    }

    private static int IndexOfVariable(
        VariableDeclarationStatementBlueprint declaration,
        LocalVariableBlueprint variable)
    {
        for (int index = 0; index < declaration.Variables.Count; index++)
        {
            if (ReferenceEquals(declaration.Variables[index], variable))
            {
                return index;
            }
        }

        return -1;
    }

    private static int IndexOfInitialization(
        LoopStatementBlueprint loop,
        StatementBlueprint initialization)
    {
        for (int index = 0; index < loop.Initializations.Count; index++)
        {
            if (ReferenceEquals(loop.Initializations[index], initialization))
            {
                return index;
            }
        }

        return -1;
    }

    private Blueprint? ResolveCurrentTypeMember(
        string name,
        Blueprint context,
        IReadOnlyList<ExpressionBlueprint>? arguments)
    {
        CompoundTypeBlueprint? containingType = GetParentCompoundType(context);
        if (containingType is null)
        {
            return null;
        }

        IEnumerable<Blueprint> members = FindMembers(containingType, name);
        if (arguments is not null)
        {
            return SelectCallable(
                members.OfType<CallableBlueprint>(),
                arguments);
        }

        return members.FirstOrDefault(member =>
                   member is VariableBlueprint or PropertyBlueprint)
               ?? members.OfType<CallableBlueprint>().FirstOrDefault();
    }

    private IEnumerable<Blueprint> FindMembers(
        CompoundTypeBlueprint type,
        string name)
    {
        return FindMembers(type, name, new HashSet<Guid>());
    }

    private IEnumerable<Blueprint> FindMembers(
        CompoundTypeBlueprint type,
        string name,
        HashSet<Guid> visited)
    {
        if (!visited.Add(type.Id))
        {
            return Enumerable.Empty<Blueprint>();
        }

        IEnumerable<Blueprint> directMembers = type.GetAllMembers()
            .OfType<Blueprint>()
            .Where(member => member is NamedBlueprint named && named.Name == name);

        IEnumerable<Blueprint> inheritedMembers = type.BaseTypes
            .Concat(type.ImplementedInterfaces)
            .Select(GetResolvedType)
            .Where(baseType => baseType is not null)
            .SelectMany(baseType => FindMembers(baseType!, name, visited));

        return directMembers.Concat(inheritedMembers);
    }

    private Blueprint? ResolveNamedDeclaration(
        string name,
        Blueprint context,
        SymbolTable localTable)
    {
        Blueprint? localDeclaration = localTable.ResolveReference(
            name,
            typeof(CompoundTypeBlueprint));
        if (localDeclaration is not null)
        {
            return localDeclaration;
        }

        string[] namespaces = GetVisibleNamespaceNames(context).ToArray();
        Blueprint? declaration = namespaces.Length == 0
            ? _symbolTable.ResolveReference(name, typeof(CompoundTypeBlueprint))
            : _symbolTable.ResolveReference(
                name,
                typeof(CompoundTypeBlueprint),
                namespaces);
        if (declaration is not null)
        {
            return declaration;
        }

        string[] importedNamespaces = context.Location.File?.Imports
            .Select(import => import.ImportedName)
            .ToArray() ?? [];
        declaration = _symbolTable.ResolveReference(
            name,
            typeof(CompoundTypeBlueprint),
            importedNamespaces);
        if (declaration is not null)
        {
            return declaration;
        }

        return (namespaces.Length == 0
                ? _symbolTable.ResolveReference(name, typeof(CallableBlueprint))
                : _symbolTable.ResolveReference(
                    name,
                    typeof(CallableBlueprint),
                    namespaces))
            ?? _symbolTable.ResolveReference(
                name,
                typeof(CallableBlueprint),
                importedNamespaces);
    }

    private IEnumerable<string> GetVisibleNamespaceNames(Blueprint context)
    {
        UnifiedNamespaceBlueprint? parentNamespace = GetParentNamespace(context);
        if (parentNamespace is null)
        {
            return Enumerable.Empty<string>();
        }

        return new[] { parentNamespace }
            .Concat(GetParentNamespaces([parentNamespace]))
            .Select(GetQualifiedNamespacePath)
            .Distinct();
    }

    private static IReadOnlyList<ExpressionBlueprint>? GetInvocationArguments(
        Blueprint target)
    {
        return target.Parent is InvocationExpressionBlueprint invocation &&
               ReferenceEquals(invocation.Target, target)
            ? invocation.Arguments
            : null;
    }

    private static CallableBlueprint? SelectCallable(
        IEnumerable<CallableBlueprint> candidates,
        IReadOnlyList<ExpressionBlueprint> arguments)
    {
        return candidates
            .Where(candidate => candidate.Parameters.Count == arguments.Count)
            .OrderByDescending(candidate => GetArgumentMatchScore(candidate, arguments))
            .FirstOrDefault();
    }

    private static int GetArgumentMatchScore(
        CallableBlueprint candidate,
        IReadOnlyList<ExpressionBlueprint> arguments)
    {
        int score = 0;
        for (int index = 0; index < arguments.Count; index++)
        {
            TypeReference? argumentType = arguments[index].ResultType;
            TypeReference parameterType = candidate.Parameters[index].Type;
            if (argumentType is null)
            {
                continue;
            }

            CompoundTypeBlueprint? argumentResolved = GetResolvedType(argumentType);
            CompoundTypeBlueprint? parameterResolved = GetResolvedType(parameterType);
            if (argumentResolved is not null &&
                ReferenceEquals(argumentResolved, parameterResolved))
            {
                score += 2;
            }
            else if (argumentType is NamedTypeReference argumentNamed &&
                     parameterType is NamedTypeReference parameterNamed &&
                     argumentNamed.Name == parameterNamed.Name)
            {
                score++;
            }
        }

        return score;
    }

    private CompoundTypeBlueprint? GetExpressionType(ExpressionBlueprint expression)
    {
        if (expression is IdentifierExpressionBlueprint identifier &&
            identifier.Identifier is "this" or "base")
        {
            CompoundTypeBlueprint? containingType = GetParentCompoundType(identifier);
            if (identifier.Identifier == "base")
            {
                return containingType?.BaseTypes
                    .Select(GetResolvedType)
                    .FirstOrDefault(type => type is not null);
            }

            return containingType;
        }

        return expression.ResultType is null
            ? null
            : GetResolvedType(expression.ResultType);
    }

    private static CompoundTypeBlueprint? GetResolvedType(TypeReference reference)
    {
        return reference switch
        {
            NamedTypeReference namedReference => namedReference.ResolvedType,
            GenericTypeReference genericReference =>
                GetResolvedType(genericReference.GenericType),
            _ => null
        };
    }

    private static TypeReference? GetDeclarationType(Blueprint declaration)
    {
        return declaration switch
        {
            VariableBlueprint variable => variable.Type,
            PropertyBlueprint property => property.Type,
            CallableBlueprint callable => callable.ReturnType,
            CompoundTypeBlueprint compoundType =>
                new NamedTypeReference(compoundType.Name)
                {
                    ResolvedType = compoundType
                },
            _ => null
        };
    }

    private static CompoundTypeBlueprint? GetParentCompoundType(Blueprint blueprint)
    {
        Blueprint? current = blueprint.Parent;
        while (current is not null)
        {
            if (current is CompoundTypeBlueprint compoundType)
            {
                return compoundType;
            }

            current = current.Parent;
        }

        return null;
    }

    private void ResolveReference(TypeReference reference, 
        SymbolTable localTable,
        Type type,
        Blueprint blueprint)
    {
        switch (reference)
        {
            case ArrayTypeReference arrayReference:
                ResolveReference(
                    arrayReference.ElementType,
                    localTable,
                    type,
                    blueprint);
                return;

            case GenericTypeReference genericReference:
                ResolveReference(
                    genericReference.GenericType,
                    localTable,
                    type,
                    blueprint);

                foreach (TypeReference typeArgument in genericReference.TypeArguments)
                {
                    ResolveReference(
                        typeArgument,
                        localTable,
                        type,
                        blueprint);
                }

                return;

        }

        if (reference is not NamedTypeReference namedReference)
        {
            return;
        }

        if (namedReference.Name.Contains('.'))
        {
            CompoundTypeBlueprint? qualifiedType =
                ResolveQualifiedType(namedReference.Name);
            if (qualifiedType is not null)
            {
                namedReference.ResolvedType = qualifiedType;
                return;
            }

            Console.WriteLine(
                $"Warning: Unable to resolve qualified type '{namedReference.Name}'.");
            return;
        }

        UnifiedNamespaceBlueprint? parentNamespace = GetParentNamespace(blueprint);
        
        // Attempt to resolve the reference in the local symbol table first.
        var result = localTable.ResolveReference(
            namedReference.Name,
            type,
            parentNamespace != null
                ? new[] { GetQualifiedNamespacePath(parentNamespace) }
                : null);

        if(result == null)
        {
            // If not found in local, attempt to resolve in the current namespaces' parents.
            if(parentNamespace != null)
            {
                var currentNamespaceList =
                    new List<UnifiedNamespaceBlueprint> { parentNamespace };
                var parentNamespaces = GetParentNamespaces(currentNamespaceList);

                var namespaces = currentNamespaceList
                    .Concat(parentNamespaces)
                    .Select(GetQualifiedNamespacePath)
                    .ToArray();

                result = _symbolTable.ResolveReference(
                    namedReference.Name,
                    type,
                    namespaces);
            }
        }

        if(result == null)
        {
            // If still not found, attempt to resolve in the imported namespaces.

            var imports = blueprint.Location.File?.Imports ?? Enumerable.Empty<ImportBlueprint>();
            string[] importNames = imports.Select(i => i.ImportedName).ToArray();
            
            result = _symbolTable.ResolveReference(
                namedReference.Name,
                type,
                importNames);
        }

        if(result != null && result is CompoundTypeBlueprint compoundType)
        {
            namedReference.ResolvedType = compoundType;
        }
        else
        {
            Console.WriteLine($"Warning: Unable to resolve reference '{namedReference.Name}' in type '{type}'.");
        }
    }

    private CompoundTypeBlueprint? ResolveQualifiedType(string qualifiedName)
    {
        string[] nameParts = qualifiedName.Split(
            '.',
            StringSplitOptions.RemoveEmptyEntries);
        if (nameParts.Length < 2)
        {
            return null;
        }

        string typeName = nameParts[^1];
        string namespaceName = string.Join('.', nameParts, 0, nameParts.Length - 1);

        return _symbolTable.Values
            .OfType<CompoundTypeBlueprint>()
            .FirstOrDefault(candidate =>
                candidate.Name == typeName &&
                GetQualifiedNamespaceName(candidate) == namespaceName);
    }

    private static string GetQualifiedNamespaceName(Blueprint blueprint)
    {
        var namespaceNames = new Stack<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        Blueprint? current = blueprint.Parent;
        while (current is not null)
        {
            if (current is UnifiedNamespaceBlueprint namespaceBlueprint)
            {
                if (seen.Add(namespaceBlueprint.Name))
                    namespaceNames.Push(namespaceBlueprint.Name);
            }
            else if (current is PartialNamespaceBlueprint partialNamespace)
            {
                if (seen.Add(partialNamespace.Name))
                    namespaceNames.Push(partialNamespace.Name);
            }

            current = current.Parent;
        }

        return string.Join('.', namespaceNames);
    }

    private static string GetQualifiedNamespacePath(
        UnifiedNamespaceBlueprint namespaceBlueprint)
    {
        var namespaceNames = new Stack<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        Blueprint? current = namespaceBlueprint;
        while (current is not null)
        {
            if (current is UnifiedNamespaceBlueprint currentNamespace)
            {
                if (seen.Add(currentNamespace.Name))
                    namespaceNames.Push(currentNamespace.Name);
            }
            else if (current is PartialNamespaceBlueprint partialNamespace)
            {
                if (seen.Add(partialNamespace.Name))
                    namespaceNames.Push(partialNamespace.Name);
            }

            current = current.Parent;
        }

        return string.Join('.', namespaceNames);
    }

    private Blueprint? ResolveImport(string name,
        Type type)
    {
        var result = _symbolTable.ResolveReference(
            name,
            type);

        return result;
    }

    private UnifiedNamespaceBlueprint? GetParentNamespace(Blueprint blueprint)
    {
        var current = blueprint.Parent;
        while (current != null)
        {
            if (current is UnifiedNamespaceBlueprint parentNamespace)
            {
                return parentNamespace;
            }
            current = current.Parent;
        }
        return null;
    }

    private IEnumerable<UnifiedNamespaceBlueprint> GetParentNamespaces(
        IEnumerable<UnifiedNamespaceBlueprint> namespaces)
    {
        var parentNamespaces = new List<UnifiedNamespaceBlueprint>();

        foreach (var ns in namespaces)
        {
            var current = ns.Parent;
            while (current != null)
            {
                if (current is UnifiedNamespaceBlueprint parentNamespace)
                {
                    parentNamespaces.Add(parentNamespace);
                }
                current = current.Parent;
            }
        }

        return parentNamespaces.Distinct();
    }
}