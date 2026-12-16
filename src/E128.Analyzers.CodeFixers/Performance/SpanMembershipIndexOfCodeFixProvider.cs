using System;
using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(SpanMembershipIndexOfCodeFixProvider))]
[Shared]
public sealed class SpanMembershipIndexOfCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds => [SpanMembershipIndexOfAnalyzer.DiagnosticId];

    public override FixAllProvider? GetFixAllProvider()
    {
        return null;
    }

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null
            || root.FindNode(context.Diagnostics[0].Location.SourceSpan, getInnermostNodeForTie: true) is not BinaryExpressionSyntax comparison
            || SpanMembershipIndexOfAnalyzer.TryMatch(comparison, semanticModel, context.CancellationToken) is not { } match
            || match.Invocation.Expression is not MemberAccessExpressionSyntax access)
        {
            return;
        }

        var renamedCall = match.Invocation.WithExpression(access.WithName(access.Name.WithIdentifier(SyntaxFactory.Identifier(
            access.Name.Identifier.LeadingTrivia,
            "Contains",
            access.Name.Identifier.TrailingTrivia))));
        if (!BindsToFrameworkContains(renamedCall, match.Invocation.SpanStart, semanticModel))
        {
            return;
        }

        ExpressionSyntax replacement = match.Negated
            ? SyntaxFactory.PrefixUnaryExpression(SyntaxKind.LogicalNotExpression, renamedCall.WithoutTrivia())
            : renamedCall.WithoutTrivia();
        replacement = replacement.WithTriviaFrom(comparison);

        var changed = context.Document.WithSyntaxRoot(root.ReplaceNode(comparison, replacement));
        CodeFixRegistration.Register(
            context,
            context.Diagnostics[0],
            "Use Contains",
            nameof(SpanMembershipIndexOfCodeFixProvider),
            _ => Task.FromResult(changed));
    }

    private static bool BindsToFrameworkContains(
        InvocationExpressionSyntax renamedCall,
        int position,
        SemanticModel semanticModel)
    {
        if (semanticModel.GetSpeculativeSymbolInfo(
                position,
                renamedCall,
                SpeculativeBindingOption.BindAsExpression).Symbol is not IMethodSymbol bound
            || !string.Equals(bound.Name, "Contains", StringComparison.Ordinal)
            || bound.ReturnType.SpecialType is not SpecialType.System_Boolean)
        {
            return false;
        }

        if (bound.ReducedFrom is { } extension)
        {
            return TypeSymbols.IsNamed(extension.ContainingType, "MemoryExtensions", "System")
                && extension.Parameters.Length == renamedCall.ArgumentList.Arguments.Count + 1;
        }

        return bound.ContainingType?.SpecialType is SpecialType.System_String
            && bound.Parameters.Length == renamedCall.ArgumentList.Arguments.Count;
    }
}
