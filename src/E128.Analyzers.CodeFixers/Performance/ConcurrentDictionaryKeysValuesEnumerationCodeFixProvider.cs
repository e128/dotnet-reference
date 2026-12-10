using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace E128.Analyzers.Performance;

/// <summary>
///     Code fix for E128331: deconstructs the concurrent dictionary pair in a foreach loop.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ConcurrentDictionaryKeysValuesEnumerationCodeFixProvider))]
[Shared]
public sealed class ConcurrentDictionaryKeysValuesEnumerationCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [ConcurrentDictionaryKeysValuesEnumerationAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        RegisterNodeFix<MemberAccessExpressionSyntax>(
            context,
            root,
            "Enumerate the dictionary pair",
            nameof(ConcurrentDictionaryKeysValuesEnumerationCodeFixProvider),
            static access => access.Parent is ForEachStatementSyntax statement
                && statement.Expression == access
                && statement.Type.IsVar,
            (access, cancellationToken) => RewriteAsync(context.Document, access, cancellationToken),
            getInnermostNodeForTie: true);

        return Task.CompletedTask;
    }

    private static async Task<Document> RewriteAsync(
        Document document,
        MemberAccessExpressionSyntax access,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null
            || access.Parent is not ForEachStatementSyntax statement
            || !statement.Type.IsVar)
        {
            return document;
        }

        var variable = statement.Identifier.ValueText;
        var receiver = access.Expression.WithoutTrivia().ToFullString();
        var tuple = string.Equals(access.Name.Identifier.ValueText, "Keys", System.StringComparison.Ordinal)
            ? $"var ({variable}, _)"
            : $"var (_, {variable})";

        var replacementText = $"foreach ({tuple} in {receiver}){statement.Statement.ToFullString()}";
        var replacement = SyntaxFactory
            .ParseStatement(replacementText)
            .WithTriviaFrom(statement)
            .WithAdditionalAnnotations(Formatter.Annotation);

        return document.WithSyntaxRoot(root.ReplaceNode(statement, replacement));
    }
}
