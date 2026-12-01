using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(SearchValuesHoistingCodeFixProvider))]
[Shared]
public sealed class SearchValuesHoistingCodeFixProvider : E128CodeFixProviderBase
{
    private const string FallbackFieldName = "_searchValues";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [SearchValuesHoistingAnalyzer.DiagnosticId];

    public override FixAllProvider? GetFixAllProvider()
    {
        return null;
    }

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);

        if (node is not InvocationExpressionSyntax invocation)
        {
            return;
        }

        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (model?.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method)
        {
            return;
        }

        var typeDeclaration = invocation.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault();
        if (typeDeclaration is null)
        {
            return;
        }

        var baseName = GetBaseName(invocation);
        var fieldName = Enumerable.Range(1, int.MaxValue - 1)
            .Select(number => number is 1
                ? baseName
                : baseName + number.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .First(candidate => !FixSyntax.HasMemberNamed(typeDeclaration, candidate, includeProperties: true, includeMethods: false));

        var fieldType = method.ReturnType.ToDisplayString();

        CodeFixRegistration.Register(context, diagnostic, "Cache in a static readonly field", nameof(SearchValuesHoistingCodeFixProvider), _ => Task.FromResult(
                    ApplyFix(context.Document, root, invocation, typeDeclaration, fieldType, fieldName)));
    }

    private static string GetBaseName(SyntaxNode invocation)
    {
        var method = invocation.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
        if (method is null || method.Identifier.ValueText.Length is 0)
        {
            return FallbackFieldName;
        }

        var name = method.Identifier.ValueText;
        return "_" + System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToLower(name[0]) + name.Substring(1) + "SearchValues";
    }

    private static Document ApplyFix(
        Document document,
        SyntaxNode root,
        InvocationExpressionSyntax invocation,
        TypeDeclarationSyntax typeDeclaration,
        string fieldType,
        string fieldName)
    {
        var field = SyntaxFactory.FieldDeclaration(
            SyntaxFactory.VariableDeclaration(SyntaxFactory.ParseTypeName(fieldType))
                .WithVariables(
                    SyntaxFactory.SingletonSeparatedList(
                        SyntaxFactory.VariableDeclarator(fieldName)
                            .WithInitializer(
                                SyntaxFactory.EqualsValueClause(invocation.WithoutTrivia())))))
            .WithModifiers(
                SyntaxFactory.TokenList(
                    SyntaxFactory.Token(SyntaxKind.PrivateKeyword),
                    SyntaxFactory.Token(SyntaxKind.StaticKeyword),
                    SyntaxFactory.Token(SyntaxKind.ReadOnlyKeyword)));

        var replacement = SyntaxFactory
            .IdentifierName(fieldName)
            .WithTriviaFrom(invocation);

        var typeWithField = InsertField(
            typeDeclaration.ReplaceNode(invocation, replacement),
            field);

        return document.WithSyntaxRoot(root.ReplaceNode(typeDeclaration, typeWithField));
    }

    /// <summary>
    ///     Static field initializers run in textual order. A field placed above a static field that
    ///     the initializer reads would see the default value, so the new field goes after the last
    ///     static field.
    /// </summary>
    private static TypeDeclarationSyntax InsertField(
        TypeDeclarationSyntax typeDeclaration,
        MemberDeclarationSyntax field)
    {
        var anchorIndex = LastStaticFieldIndex(typeDeclaration);
        if (anchorIndex < 0)
        {
            return FixSyntax.InsertFieldAsFirstMember(
                typeDeclaration,
                field,
                separateFromFollowingMember: typeDeclaration.Members.FirstOrDefault() is not FieldDeclarationSyntax);
        }

        return InsertFieldAfter(
            typeDeclaration,
            typeDeclaration.Members[anchorIndex],
            anchorIndex,
            field);
    }

    private static int LastStaticFieldIndex(TypeDeclarationSyntax typeDeclaration)
    {
        var index = -1;

        for (var i = 0; i < typeDeclaration.Members.Count; i++)
        {
            if (typeDeclaration.Members[i] is FieldDeclarationSyntax field
                && field.Modifiers.Any(SyntaxKind.StaticKeyword))
            {
                index = i;
            }
        }

        return index;
    }

    private static TypeDeclarationSyntax InsertFieldAfter(
        TypeDeclarationSyntax typeDeclaration,
        MemberDeclarationSyntax anchor,
        int anchorIndex,
        MemberDeclarationSyntax field)
    {
        var fieldWithIndent = field
            .WithLeadingTrivia(SyntaxFactory.Whitespace(FixSyntax.MemberIndentation(anchor)))
            .WithTrailingTrivia(SyntaxFactory.EndOfLine(FixSyntax.LineBreak(anchor)));

        return typeDeclaration.WithMembers(
            typeDeclaration.Members.Insert(anchorIndex + 1, fieldWithIndent));
    }
}
