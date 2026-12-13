using IR.Blueprints;
using IR.Blueprints.Organization;
using IR.Blueprints.Statements;
using Parsers;
using Translation.Helpers;
using Translation.Mappers;

namespace Translation;

public class ParsedResultTranslator
{
    private readonly DeclarationMapper _declarationMapper;
    private readonly ImportMapper _importMapper;
    private readonly StatementMapper _statementMapper;

    public ParsedResultTranslator()
    {
        TypeReferenceMapper typeReferenceMapper = new();

        ExpressionMapper expressionMapper = new(typeReferenceMapper);

        FieldMapper fieldMapper = new(
            typeReferenceMapper,
            expressionMapper);

        PropertyAccessorMapper accessorMapper = new();

        PropertyMapper propertyMapper = new(
            typeReferenceMapper,
            accessorMapper,
            expressionMapper);

        NamespaceMapper namespaceMapper = new();

        LocalVariableMapper localVariableMapper = new(
            typeReferenceMapper,
            expressionMapper);

        StatementMapper statementMapper = new(
            expressionMapper,
            localVariableMapper,
            typeReferenceMapper);
        _statementMapper = statementMapper;

        ParameterMapper parameterMapper = new(typeReferenceMapper);

        CallableMapper callableMapper = new(
            typeReferenceMapper,
            parameterMapper,
            statementMapper);

        EnumMemberMapper enumMemberMapper = new(expressionMapper);

        CompoundTypeMapper compoundTypeMapper = new(
            fieldMapper,
            enumMemberMapper,
            propertyMapper,
            callableMapper,
            typeReferenceMapper);

        _declarationMapper = new DeclarationMapper(
            namespaceMapper,
            compoundTypeMapper);

        _importMapper = new ImportMapper();
    }

    public FileBlueprint Translate(
        ParseResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.Root is not CompilationUnitElement CompilationUnit)
        {
            throw new ArgumentException(
                "Expected a CompilationUnit as the root element.",
                nameof(result));      
        }

        FileBlueprint file = new(CompilationUnit.Filepath, CompilationUnit.Language);

        foreach (ParsedElement child in result.Root.Children)
        {
            try
            {
                switch (child.Kind)
                {
                    case ElementKind.Import:
                        file.AddImport(_importMapper.Map(child));
                        break;

                    case ElementKind.Identifier:
                        break;

                    case ElementKind.GlobalStatement:
                        file.AddGlobalStatement(_statementMapper.Map(child));
                        break;

                    default:
                        Blueprint? declaration = _declarationMapper.Map(child, file);

                        if (declaration is null)
                        {
                            if(child is UnknownElement unknownElement)
                            {
                                file.AddUnsupportedElement(unknownElement);
                            }
                            else
                            {
                                throw ParsedElementTranslationException.For(
                                    child,
                                    new ArgumentException(
                                        "Declaration cannot be null for a known parsed element."));
                            }
                        }
                        else
                        {
                            file.AddDeclaration(declaration);
                        }
                        break;
                }
            }
            catch (Exception exception) when (
                exception is not ParsedElementTranslationException)
            {
                throw ParsedElementTranslationException.For(child, exception);
            }
        }

        MapperHelper.SetLocation(file, CompilationUnit);

        return file;
    }
}
