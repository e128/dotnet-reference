using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

/// <summary>
///     Code fix for E128432: unwraps a minimal API handler result wrapper and returns the value
///     expression directly. The analyzer reports only shapes this fix can repair.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MinimalApiResultWrapperCodeFixProvider))]
[Shared]
public sealed class MinimalApiResultWrapperCodeFixProvider : E128CodeFixProviderBase
{
    private const string Title = "Return the value directly";

    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [MinimalApiResultWrapperAnalyzer.DiagnosticId];

    /// <inheritdoc />
    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        if (node is not InvocationExpressionSyntax invocation
            || invocation.ArgumentList.Arguments.Count is not 1
            || invocation.FirstAncestorOrSelf<AnonymousFunctionExpressionSyntax>() is not { ExpressionBody: { } body }
            || ExpressionUnwrapper.Parentheses(body) != invocation)
        {
            return Task.CompletedTask;
        }

        var replacement = invocation.ArgumentList.Arguments[0].Expression
            .WithoutTrivia()
            .WithTriviaFrom(invocation);
        var changed = context.Document.WithSyntaxRoot(root.ReplaceNode(invocation, replacement));

        CodeFixRegistration.Register(
            context,
            diagnostic,
            Title,
            nameof(MinimalApiResultWrapperCodeFixProvider),
            _ => Task.FromResult(changed));

        return Task.CompletedTask;
    }
}
