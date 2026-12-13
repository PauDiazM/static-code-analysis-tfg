using IR.Blueprints;
using IR.Blueprints.Organization;
using IR.Blueprints.Statements;
using Parsers;
using Translation.Helpers;
using Translation.Mappers;

namespace Translation;

public class ParsedResultTranslator
{
    public FileBlueprint Translate(
        ParseResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.Root is not CompilationUnitElement compilationUnit)
        {
            throw new ArgumentException(
                "Expected a CompilationUnit as the root element.",
                nameof(result));
        }

        FileBlueprint file = new(compilationUnit.Filepath, compilationUnit.Language);
        void ReportUnsupported(ParsedElement element, string reason)
        {
            file.AddUnsupportedElement(new UnknownElement(element.Kind)
            {
                Location = element.Location,
                Text = element.Text,
                Content = element is UnknownElement unknown ? unknown.Content : element.Text,
                NodeKind = element is UnknownElement source ? source.NodeKind : element.Kind.ToString(),
                Reason = reason
            });
        }

        TypeReferenceMapper typeReferenceMapper = new(ReportUnsupported);

        ExpressionMapper expressionMapper = new(typeReferenceMapper, ReportUnsupported);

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
            typeReferenceMapper,
            ReportUnsupported);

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
            typeReferenceMapper,
            ReportUnsupported);

        DeclarationMapper declarationMapper = new(
            namespaceMapper,
            compoundTypeMapper,
            ReportUnsupported);
        ImportMapper importMapper = new();

        foreach (ParsedElement child in result.Root.Children)
        {
            try
            {
                switch (child.Kind)
                {
                    case ElementKind.Import:
                        file.AddImport(importMapper.Map(child));
                        break;

                    case ElementKind.Identifier:
                        break;

                    case ElementKind.GlobalStatement:
                        file.AddGlobalStatement(statementMapper.Map(child));
                        break;

                    default:
                        Blueprint? declaration = declarationMapper.Map(child, file);

                        if (declaration is null)
                        {
                            ReportUnsupported(child, $"No declaration mapper is available for {child.Kind}.");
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

        MapperHelper.SetLocation(file, compilationUnit);

        return file;
    }
}
