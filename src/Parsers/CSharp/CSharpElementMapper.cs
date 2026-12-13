using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Factories.Languages;
using Source;
using Microsoft.CodeAnalysis.CSharp;

namespace Parsers.Roslyn;

internal sealed class CSharpElementMapper
{
    private static readonly Dictionary<Type, ElementKind> NodeKinds = new()
    {
        [typeof(CompilationUnitSyntax)] = ElementKind.CompilationUnit,
        [typeof(UsingDirectiveSyntax)] = ElementKind.Import,
        [typeof(NamespaceDeclarationSyntax)] = ElementKind.Namespace,
        [typeof(FileScopedNamespaceDeclarationSyntax)] = ElementKind.Namespace,
        [typeof(ClassDeclarationSyntax)] = ElementKind.Class,
        [typeof(StructDeclarationSyntax)] = ElementKind.Struct,
        [typeof(InterfaceDeclarationSyntax)] = ElementKind.Interface,
        [typeof(RecordDeclarationSyntax)] = ElementKind.Record,
        [typeof(EnumDeclarationSyntax)] = ElementKind.Enum,
        [typeof(EnumMemberDeclarationSyntax)] = ElementKind.EnumMember,
        [typeof(MethodDeclarationSyntax)] = ElementKind.Method,
        [typeof(ConstructorDeclarationSyntax)] = ElementKind.Constructor,
        [typeof(DestructorDeclarationSyntax)] = ElementKind.Destructor,
        [typeof(LocalFunctionStatementSyntax)] = ElementKind.Callable,
        [typeof(PropertyDeclarationSyntax)] = ElementKind.Property,
        [typeof(AccessorListSyntax)] = ElementKind.AccessorList,
        [typeof(AccessorDeclarationSyntax)] = ElementKind.Accessor,
        [typeof(IndexerDeclarationSyntax)] = ElementKind.Indexer,
        [typeof(FieldDeclarationSyntax)] = ElementKind.Field,
        [typeof(EventDeclarationSyntax)] = ElementKind.Event,
        [typeof(DelegateDeclarationSyntax)] = ElementKind.Delegate,
        [typeof(ParameterListSyntax)] = ElementKind.ParameterList,
        [typeof(ParameterSyntax)] = ElementKind.Parameter,
        [typeof(VariableDeclarationSyntax)] = ElementKind.VariableDeclaration,
        [typeof(VariableDeclaratorSyntax)] = ElementKind.VariableDeclarator,
        [typeof(DeclarationPatternSyntax)] = ElementKind.VariableDeclaration,
        [typeof(ConstantPatternSyntax)] = ElementKind.ConstantDeclaration,
        [typeof(BaseListSyntax)] = ElementKind.InheritanceList,
        [typeof(SimpleBaseTypeSyntax)] = ElementKind.InheritedType,
        [typeof(PredefinedTypeSyntax)] = ElementKind.PredefinedType,
        [typeof(IdentifierNameSyntax)] = ElementKind.Identifier,
        [typeof(SingleVariableDesignationSyntax)] = ElementKind.Identifier,
        [typeof(GenericNameSyntax)] = ElementKind.GenericName,
        [typeof(QualifiedNameSyntax)] = ElementKind.QualifiedName,
        [typeof(ArrayTypeSyntax)] = ElementKind.ArrayType,
        [typeof(ArrayRankSpecifierSyntax)] = ElementKind.ArrayDimensionList,
        [typeof(OmittedArraySizeExpressionSyntax)] = ElementKind.ArrayDimension,
        [typeof(NullableTypeSyntax)] = ElementKind.NullableType,
        [typeof(BlockSyntax)] = ElementKind.Block,
        [typeof(LocalDeclarationStatementSyntax)] = ElementKind.LocalDeclaration,
        [typeof(ExpressionStatementSyntax)] = ElementKind.ExpressionStatement,
        [typeof(ReturnStatementSyntax)] = ElementKind.Return,
        [typeof(ThrowStatementSyntax)] = ElementKind.Throw,
        [typeof(BreakStatementSyntax)] = ElementKind.Break,
        [typeof(ContinueStatementSyntax)] = ElementKind.Continue,
        [typeof(IfStatementSyntax)] = ElementKind.If,
        [typeof(ElseClauseSyntax)] = ElementKind.Else,
        [typeof(ForStatementSyntax)] = ElementKind.For,
        [typeof(ForEachStatementSyntax)] = ElementKind.ForEach,
        [typeof(WhileStatementSyntax)] = ElementKind.While,
        [typeof(DoStatementSyntax)] = ElementKind.DoWhile,
        [typeof(SwitchStatementSyntax)] = ElementKind.Switch,
        [typeof(SwitchSectionSyntax)] = ElementKind.SwitchSection,
        [typeof(TryStatementSyntax)] = ElementKind.Try,
        [typeof(CatchClauseSyntax)] = ElementKind.Catch,
        [typeof(FinallyClauseSyntax)] = ElementKind.Finally,
        [typeof(InvocationExpressionSyntax)] = ElementKind.Invocation,
        [typeof(MemberAccessExpressionSyntax)] = ElementKind.MemberAccess,
        [typeof(ArgumentListSyntax)] = ElementKind.ArgumentList,
        [typeof(BracketedArgumentListSyntax)] = ElementKind.ArgumentList,
        [typeof(ArgumentSyntax)] = ElementKind.Argument,
        [typeof(TypeArgumentListSyntax)] = ElementKind.TypeArgumentList,
        [typeof(LiteralExpressionSyntax)] = ElementKind.Literal,
        [typeof(AssignmentExpressionSyntax)] = ElementKind.Assignment,
        [typeof(BinaryExpressionSyntax)] = ElementKind.BinaryExpression,
        [typeof(PrefixUnaryExpressionSyntax)] = ElementKind.PrefixUnaryExpression,
        [typeof(PostfixUnaryExpressionSyntax)] = ElementKind.PostfixUnaryExpression,
        [typeof(UnaryPatternSyntax)] = ElementKind.UnaryExpression,
        [typeof(ConditionalExpressionSyntax)] = ElementKind.ConditionalExpression,
        [typeof(ThrowExpressionSyntax)] = ElementKind.ThrowExpression,
        [typeof(SwitchExpressionSyntax)] = ElementKind.SwitchExpression,
        [typeof(SwitchExpressionArmSyntax)] = ElementKind.SwitchExpressionArm,
        [typeof(WhenClauseSyntax)] = ElementKind.WhenClause,
        [typeof(ObjectCreationExpressionSyntax)] = ElementKind.ObjectCreation,
        [typeof(ImplicitObjectCreationExpressionSyntax)] = ElementKind.ImplicitObjectCreation,
        [typeof(ElementAccessExpressionSyntax)] = ElementKind.ElementAccess,
        [typeof(ParenthesizedExpressionSyntax)] = ElementKind.ParenthesizedExpression,
        [typeof(CastExpressionSyntax)] = ElementKind.Cast,
        [typeof(AwaitExpressionSyntax)] = ElementKind.Await,
        [typeof(ConditionalAccessExpressionSyntax)] = ElementKind.ConditionalAccess,
        [typeof(AnonymousMethodExpressionSyntax)] = ElementKind.AnonymousMethod,
        [typeof(SimpleLambdaExpressionSyntax)] = ElementKind.Lambda,
        [typeof(ParenthesizedLambdaExpressionSyntax)] = ElementKind.Lambda,
        [typeof(InterpolatedStringExpressionSyntax)] = ElementKind.InterpolatedString,
        [typeof(InterpolatedStringTextSyntax)] = ElementKind.InterpolatedText,
        [typeof(InterpolationSyntax)] = ElementKind.Interpolation,
        [typeof(IsPatternExpressionSyntax)] = ElementKind.IsExpression,
        [typeof(InitializerExpressionSyntax)] = ElementKind.Initializer,
        [typeof(ArrayCreationExpressionSyntax)] = ElementKind.ArrayCreation,
        [typeof(ImplicitArrayCreationExpressionSyntax)] = ElementKind.ImplicitArrayCreation,
        [typeof(CollectionExpressionSyntax)] = ElementKind.CollectionExpression,
        [typeof(ArrowExpressionClauseSyntax)] = ElementKind.ArrowExpression,
        [typeof(EqualsValueClauseSyntax)] = ElementKind.EqualsValue,
        [typeof(AttributeSyntax)] = ElementKind.Attribute,
        [typeof(AttributeListSyntax)] = ElementKind.AttributeList,
        [typeof(GlobalStatementSyntax)] = ElementKind.GlobalStatement,
    };

    private readonly ElementTranslator _elementTranslator = new();
    public ParsedElement Map(SyntaxNode syntaxNode)
    {
        ElementKind kind = NodeKinds.GetValueOrDefault(syntaxNode.GetType(), ElementKind.Unknown);
        ParsedElement element = _elementTranslator.Translate(kind);
        
        element.Location = CalculateElementLocation(syntaxNode);
        element.Text = syntaxNode.ToString();

        PopulateElementData(element, syntaxNode);

        if (syntaxNode is SwitchExpressionArmSyntax switchArm)
        {
            element.Children.Add(MapSwitchPattern(switchArm.Pattern));
            if (switchArm.WhenClause is not null)
            {
                element.Children.Add(Map(switchArm.WhenClause));
            }
            element.Children.Add(Map(switchArm.Expression));
        }
        else if (element is LoopElement loop
            && (syntaxNode is ForStatementSyntax
                or ForEachStatementSyntax
                or WhileStatementSyntax
                or DoStatementSyntax))
        {
            PopulateLoopChildren(loop, syntaxNode);
        }
        else
        {
            foreach (SyntaxNode child in GetChildren(syntaxNode))
            {
                element.Children.Add(Map(child));
            }
        }

        PopulateDerivedElementData(element, syntaxNode);

        return element;
    }

    private SwitchPatternElement MapSwitchPattern(PatternSyntax pattern)
    {
        var result = new SwitchPatternElement
        {
            Text = pattern.ToString(),
            Location = CalculateElementLocation(pattern)
        };
        ParsedElement patternTree = Map(pattern);
        result.Children.Add(patternTree);

        foreach (SyntaxNode node in pattern.DescendantNodesAndSelf())
        {
            TypeSyntax? type = node switch
            {
                DeclarationPatternSyntax declaration => declaration.Type,
                TypePatternSyntax typePattern => typePattern.Type,
                RecursivePatternSyntax recursive => recursive.Type,
                _ => null
            };
            if (type is not null && !type.IsVar)
            {
                ParsedElement? reference = FindPatternNode(patternTree, type);
                if (reference is not null)
                {
                    result.AddTypeReference(reference);
                }
            }

            ExpressionSyntax? expression = node switch
            {
                ConstantPatternSyntax constant => constant.Expression,
                RelationalPatternSyntax relational => relational.Expression,
                _ => null
            };
            if (expression is not null)
            {
                foreach (ExpressionSyntax reference in GetPatternExpressionReferences(expression))
                {
                    ParsedElement? parsedReference = FindPatternNode(patternTree, reference);
                    if (parsedReference is not null)
                    {
                        result.AddExpressionReference(parsedReference);
                    }
                }
            }
        }

        return result;
    }

    private static ParsedElement? FindPatternNode(ParsedElement root, SyntaxNode node)
    {
        ElementKind kind = NodeKinds.GetValueOrDefault(node.GetType(), ElementKind.Unknown);
        if (root.Kind == kind
            && root.Location.Span.StartOffset == node.SpanStart
            && root.Location.Span.Length == node.Span.Length)
        {
            return root;
        }

        foreach (ParsedElement child in root.Children)
        {
            ParsedElement? match = FindPatternNode(child, node);
            if (match is not null)
            {
                return match;
            }
        }

        return null;
    }

    private static IEnumerable<ExpressionSyntax> GetPatternExpressionReferences(SyntaxNode node)
    {
        if (node is MemberAccessExpressionSyntax member && IsSimplePatternReceiver(member.Expression))
        {
            yield return member;
            yield break;
        }

        if (node is IdentifierNameSyntax identifier)
        {
            yield return identifier;
            yield break;
        }

        foreach (SyntaxNode child in node.ChildNodes())
        {
            foreach (ExpressionSyntax reference in GetPatternExpressionReferences(child))
            {
                yield return reference;
            }
        }
    }

    private static bool IsSimplePatternReceiver(ExpressionSyntax expression) =>
        expression is IdentifierNameSyntax or GenericNameSyntax or PredefinedTypeSyntax
        || expression is MemberAccessExpressionSyntax member
            && IsSimplePatternReceiver(member.Expression);

    private void PopulateLoopChildren(
        LoopElement loop,
        SyntaxNode syntaxNode)
    {
        switch (syntaxNode)
        {
            case ForStatementSyntax forStatement:
                if (forStatement.Declaration is not null)
                {
                    loop.AddInitialization(
                        MapLoopChild(loop, forStatement.Declaration));
                }
                else
                {
                    foreach (SyntaxNode initializer in forStatement.Initializers)
                    {
                        loop.AddInitialization(MapLoopChild(loop, initializer));
                    }
                }

                if (forStatement.Condition is not null)
                {
                    loop.Condition = MapLoopChild(loop, forStatement.Condition);
                }

                foreach (SyntaxNode update in forStatement.Incrementors)
                {
                    loop.AddUpdate(MapLoopChild(loop, update));
                }

                loop.Body = MapLoopChild(loop, forStatement.Statement);
                break;

            case ForEachStatementSyntax forEachStatement:
                loop.IterationVariableType = MapLoopChild(
                    loop,
                    forEachStatement.Type);
                loop.IterationVariableName =
                    MapIdentifierToken(forEachStatement.Identifier);
                loop.Children.Add(loop.IterationVariableName);
                loop.IterationSource = MapLoopChild(
                    loop,
                    forEachStatement.Expression);
                loop.Body = MapLoopChild(loop, forEachStatement.Statement);
                break;

            case WhileStatementSyntax whileStatement:
                loop.Condition = MapLoopChild(loop, whileStatement.Condition);
                loop.Body = MapLoopChild(loop, whileStatement.Statement);
                break;

            case DoStatementSyntax doStatement:
                loop.Body = MapLoopChild(loop, doStatement.Statement);
                loop.Condition = MapLoopChild(loop, doStatement.Condition);
                break;
        }
    }

    private ParsedElement MapLoopChild(
        LoopElement loop,
        SyntaxNode syntaxNode)
    {
        ParsedElement child = Map(syntaxNode);
        loop.Children.Add(child);
        return child;
    }

    private IdentifierElement MapIdentifierToken(SyntaxToken token)
    {
        var identifier = (IdentifierElement)_elementTranslator.Translate(
            ElementKind.Identifier);
        identifier.Name = token.ValueText;
        identifier.Text = token.Text;
        identifier.Location = CalculateTokenLocation(token);
        return identifier;
    }

    private static SourceLocation CalculateTokenLocation(SyntaxToken token)
    {
        FileLinePositionSpan lineSpan = token.GetLocation().GetLineSpan();
        return new SourceLocation(
            new SourceSpan(token.SpanStart, token.Span.Length),
            lineSpan.StartLinePosition.Line + 1,
            lineSpan.StartLinePosition.Character + 1,
            lineSpan.EndLinePosition.Line + 1,
            lineSpan.EndLinePosition.Character + 1);
    }

    private static void PopulateElementData(ParsedElement element, SyntaxNode syntaxNode)
    {
        switch (element)
        {
            case ImportElement import when syntaxNode is UsingDirectiveSyntax usingDirective:
                import.ImportedName = usingDirective.Name?.ToString() ?? string.Empty;
                import.Alias = usingDirective.Alias?.Name.Identifier.ValueText;
                import.IsGlobal = usingDirective.GlobalKeyword != default;
                import.IsStatic = usingDirective.StaticKeyword != default;
                break;

            case ParameterElement parameter when syntaxNode is ParameterSyntax parameterSyntax:
                parameter.Name = parameterSyntax.Identifier.ValueText;
                parameter.Type = parameterSyntax.Type?.ToString() ?? string.Empty;
                parameter.IsNullable = parameterSyntax.Type is NullableTypeSyntax;
                PopulateModifiers(parameter, parameterSyntax);
                break;

            case AccessorElement accessor when syntaxNode is AccessorDeclarationSyntax accessorSyntax:
                accessor.Keyword = accessorSyntax.Keyword.ValueText;
                accessor.Modifiers = accessorSyntax.Modifiers
                    .Select(modifier => modifier.ValueText)
                    .ToList();
                break;

            case DeclarationElement declaration:
                declaration.Name = syntaxNode switch
                {
                    BaseNamespaceDeclarationSyntax namespaceDeclaration =>
                        namespaceDeclaration.Name.ToString(),
                    BaseTypeDeclarationSyntax typeDeclaration =>
                        typeDeclaration.Identifier.ValueText,
                    EnumMemberDeclarationSyntax enumMember =>
                        enumMember.Identifier.ValueText,
                    LocalFunctionStatementSyntax localFunction =>
                        localFunction.Identifier.ValueText,
                    _ => string.Empty
                };

                PopulateModifiers(declaration, syntaxNode);

                switch (declaration)
                {
                    case CallableElement callable:
                        PopulateCallable(callable, syntaxNode);
                        break;

                    case VariableElement variable
                        when syntaxNode is VariableDeclaratorSyntax declarator:
                        variable.Name = declarator.Identifier.ValueText;
                        break;

                    case PropertyElement property
                        when syntaxNode is PropertyDeclarationSyntax propertyDeclaration:
                        property.Name = propertyDeclaration.Identifier.ValueText;
                        property.Type = propertyDeclaration.Type 
                            is NullableTypeSyntax nullableType ?
                            nullableType.ElementType.ToString()
                            : propertyDeclaration.Type.ToString();
                        property.IsNullable = propertyDeclaration.Type is NullableTypeSyntax;
                        break;
                }

                break;

            case IdentifierElement identifier:
                identifier.Name = syntaxNode switch
                {
                    IdentifierNameSyntax identifierName => identifierName.Identifier.ValueText,
                    SingleVariableDesignationSyntax designation => designation.Identifier.ValueText,
                    _ => string.Empty
                };
                break;

            case LiteralElement literal when syntaxNode is LiteralExpressionSyntax literalSyntax:
                literal.Value = literalSyntax.Token.ValueText;
                break;

            case OperatorElement @operator:
                @operator.Operator = syntaxNode switch
                {
                    AssignmentExpressionSyntax assignment => assignment.OperatorToken.ValueText,
                    BinaryExpressionSyntax binary => binary.OperatorToken.ValueText,
                    PrefixUnaryExpressionSyntax prefix => prefix.OperatorToken.ValueText,
                    PostfixUnaryExpressionSyntax postfix => postfix.OperatorToken.ValueText,
                    UnaryPatternSyntax unaryPattern => unaryPattern.OperatorToken.ValueText,
                    _ => string.Empty
                };
                break;

            case IsExpressionElement isExpression
                when syntaxNode is IsPatternExpressionSyntax isPatternExpression:
                isExpression.Pattern = isPatternExpression.Pattern.ToString();
                break;

            case GenericNameElement genericName
                when syntaxNode is GenericNameSyntax genericNameSyntax:
                genericName.BaseType = genericNameSyntax.Identifier.ValueText;
                break;
            
            case CompilationUnitElement compilationUnit:
                compilationUnit.Filepath = syntaxNode.SyntaxTree.FilePath;
                compilationUnit.Language = Language.CSharp;
                break;

            case UnknownElement unknownElement:
                unknownElement.Content = syntaxNode.ToFullString();
                unknownElement.NodeKind = syntaxNode.Kind().ToString();
                unknownElement.IsExpression = syntaxNode is ExpressionSyntax and not TypeSyntax;
                unknownElement.IsStatement = syntaxNode is StatementSyntax;
                unknownElement.IsMember = syntaxNode is MemberDeclarationSyntax;
                unknownElement.IsType = syntaxNode is TypeSyntax;
                break;
        }
    }

    private static void PopulateDerivedElementData(
        ParsedElement element,
        SyntaxNode syntaxNode)
    {
        switch (syntaxNode)
        {
            case VariableDeclarationSyntax variableDeclaration:
                string type = variableDeclaration.Type is NullableTypeSyntax nullableType
                    ? nullableType.ElementType.ToString()
                    : variableDeclaration.Type.ToString();

                bool isNullable = variableDeclaration.Type is NullableTypeSyntax;

                foreach (VariableElement child in element.Children.OfType<VariableElement>())
                {
                    child.Type = type;
                    child.IsNullable = isNullable;
                }
                break;
            case GenericNameSyntax:
                if (element is GenericNameElement genericName &&
                    element.Children.FirstOrDefault(
                        child => child.Kind == ElementKind.TypeArgumentList) is ParsedElement typeArgumentList)
                {
                    foreach (ParsedElement argument in typeArgumentList.Children)
                    {
                        genericName.AddArgumentType(argument);
                    }
                }
                break;
        }
    }

    private static void PopulateModifiers(DeclarationElement declaration, SyntaxNode syntaxNode)
    {
        IEnumerable<SyntaxToken> modifiers = syntaxNode switch
        {
            LocalDeclarationStatementSyntax localDec => localDec.Modifiers,
            ParameterSyntax parameter => parameter.Modifiers,
            MemberDeclarationSyntax member => member.Modifiers,
            LocalFunctionStatementSyntax localFunction => localFunction.Modifiers,
            _ => []
        };

        foreach (SyntaxToken modifier in modifiers)
        {
            declaration.AddModifier(modifier.ValueText);
        }
    }

    private static void PopulateCallable(CallableElement callable, SyntaxNode syntaxNode)
    {
        switch (syntaxNode)
        {
            case MethodDeclarationSyntax method:
                callable.Name = method.Identifier.ValueText;
                callable.ReturnType = method.ReturnType.ToString();
                break;
            case ConstructorDeclarationSyntax constructor:
                callable.Name = constructor.Identifier.ValueText;
                break;
            case DestructorDeclarationSyntax destructor:
                callable.Name = destructor.Identifier.ValueText;
                break;
            case LocalFunctionStatementSyntax localFunction:
                callable.Name = localFunction.Identifier.ValueText;
                callable.ReturnType = localFunction.ReturnType.ToString();
                break;
        }
    }

    private static IEnumerable<SyntaxNode> GetChildren(SyntaxNode syntaxNode)
    {
        switch (syntaxNode)
        {
            case MethodDeclarationSyntax method:
                return CallableChildren(
                    method.ReturnType,
                    method.ParameterList,
                    method.Body,
                    method.ExpressionBody);
            case ConstructorDeclarationSyntax constructor:
                return CallableChildren(
                    null,
                    constructor.ParameterList,
                    constructor.Body,
                    constructor.ExpressionBody);
            case DestructorDeclarationSyntax destructor:
                return CallableChildren(
                    null,
                    destructor.ParameterList,
                    destructor.Body,
                    destructor.ExpressionBody);
            case LocalFunctionStatementSyntax localFunction:
                return CallableChildren(
                    localFunction.ReturnType,
                    localFunction.ParameterList,
                    localFunction.Body,
                    localFunction.ExpressionBody);
            case InvocationExpressionSyntax invocation:
                return [invocation.Expression, invocation.ArgumentList];
            case MemberAccessExpressionSyntax memberAccess:
                return [memberAccess.Expression, memberAccess.Name];
            case ArgumentSyntax argument:
                return [argument.Expression];
            case ConstantPatternSyntax constantPattern:
                return [constantPattern.Expression];
            default:
                return syntaxNode.ChildNodes();
        }
    }

    private static IEnumerable<SyntaxNode> CallableChildren(
        TypeSyntax? returnType,
        ParameterListSyntax parameterList,
        BlockSyntax? body,
        ArrowExpressionClauseSyntax? expressionBody)
    {
        if (returnType is not null)
        {
            yield return returnType;
        }

        yield return parameterList;

        if (body is not null)
        {
            yield return body;
        }

        if (expressionBody is not null)
        {
            yield return expressionBody;
        }
    }

    private static SourceLocation CalculateElementLocation(SyntaxNode syntaxNode)
    {
        SourceSpan span = new SourceSpan(syntaxNode.SpanStart, syntaxNode.Span.Length);
        FileLinePositionSpan lineSpan = syntaxNode.GetLocation().GetLineSpan();

        return new SourceLocation(
            span,
            lineSpan.StartLinePosition.Line + 1,
            lineSpan.StartLinePosition.Character + 1,
            lineSpan.EndLinePosition.Line + 1,
            lineSpan.EndLinePosition.Character + 1);
    }
}
