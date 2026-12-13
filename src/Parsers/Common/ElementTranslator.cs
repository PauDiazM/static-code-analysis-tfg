using Parsers;

public class ElementTranslator : IElementTranslator
{
    public ParsedElement Translate(ElementKind kind)
    {
        return kind switch
        {
            ElementKind.Import => new ImportElement(),
            ElementKind.Accessor => new AccessorElement(),
            ElementKind.Class or ElementKind.Struct or ElementKind.Template
                or ElementKind.Interface or ElementKind.Record or ElementKind.Enum
                or ElementKind.EnumMember
                or ElementKind.Namespace => new DeclarationElement(kind),
            ElementKind.Callable or ElementKind.Method
                or ElementKind.Constructor or ElementKind.Destructor
                => new CallableElement(kind),
            ElementKind.Parameter => new ParameterElement(),
            ElementKind.Identifier => new IdentifierElement(),
            ElementKind.Literal => new LiteralElement(),
            ElementKind.BinaryExpression or ElementKind.PrefixUnaryExpression
                or ElementKind.PostfixUnaryExpression or ElementKind.UnaryExpression
                or ElementKind.Assignment => new OperatorElement(kind),
            ElementKind.IsExpression => new IsExpressionElement(),
            ElementKind.SwitchPattern => new SwitchPatternElement(),
            ElementKind.VariableDeclarator => new VariableElement(),
            ElementKind.Property => new PropertyElement(),
            ElementKind.Field => new DeclarationElement(kind),
            ElementKind.LocalDeclaration => new DeclarationElement(kind),
            ElementKind.For or ElementKind.ForEach or ElementKind.While
                or ElementKind.DoWhile => new LoopElement(kind),
            ElementKind.GenericName => new GenericNameElement(),
            ElementKind.CompilationUnit => new CompilationUnitElement(),
            ElementKind.Unknown => new UnknownElement(kind),
            _ => new ParsedElement(kind)
        };
    }
}