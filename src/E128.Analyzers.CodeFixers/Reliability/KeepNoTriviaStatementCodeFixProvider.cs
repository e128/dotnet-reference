using System;
using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Code fix for E128378: replaces <c lang="csharp">SyntaxRemoveOptions.KeepNoTrivia</c> with
///     <c lang="csharp">SyntaxRemoveOptions.KeepUnbalancedDirectives</c> on the same call. The fix
///     registers only for the exact member access, with a simple name or a qualified name for the
///     <c lang="csharp">SyntaxRemoveOptions</c> type. A bare member name from a static import, or an
///     alias for the type, keeps its code.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(KeepNoTriviaStatementCodeFixProvider))]
[Shared]
public sealed class KeepNoTriviaStatementCodeFixProvider : E128CodeFixProviderBase
{
    private const string OptionsTypeName = "SyntaxRemoveOptions";

    private const string KeepNoTriviaName = "KeepNoTrivia";

    private const string KeepUnbalancedDirectivesName = "KeepUnbalancedDirectives";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [KeepNoTriviaStatementAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        RegisterNodeFix<MemberAccessExpressionSyntax>(
            context,
            root,
            "Keep the directives",
            nameof(KeepNoTriviaStatementCodeFixProvider),
            IsExactOption,
            (access, cancellationToken) => ReplaceOptionAsync(context.Document, access, cancellationToken),
            getInnermostNodeForTie: true);

        return Task.CompletedTask;
    }

    private static bool IsExactOption(MemberAccessExpressionSyntax access)
    {
        return access.IsKind(SyntaxKind.SimpleMemberAccessExpression)
               && access.Name is IdentifierNameSyntax name
               && string.Equals(name.Identifier.ValueText, KeepNoTriviaName, StringComparison.Ordinal)
               && string.Equals(GetRightmostName(access.Expression), OptionsTypeName, StringComparison.Ordinal);
    }

    private static string? GetRightmostName(ExpressionSyntax expression)
    {
        return expression switch
        {
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            MemberAccessExpressionSyntax { Name: IdentifierNameSyntax name } => name.Identifier.ValueText,
            _ => null,
        };
    }

    private static async Task<Document> ReplaceOptionAsync(
        Document document,
        MemberAccessExpressionSyntax access,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var replacement = access.WithName(
            SyntaxFactory.IdentifierName(KeepUnbalancedDirectivesName).WithTriviaFrom(access.Name));

        return document.WithSyntaxRoot(root.ReplaceNode(access, replacement));
    }
}
