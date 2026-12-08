using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Code fix for E128325: removes <c lang="csharp">async</c> and returns the awaited task
///     directly. The fix applies when the await is the only statement or the expression body. A
///     member with earlier statements gets no action, because a synchronous exception from those
///     statements would escape instead of faulting the task.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(UnnecessaryAsyncStateMachineCodeFixProvider))]
[Shared]
public sealed class UnnecessaryAsyncStateMachineCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds => [UnnecessaryAsyncStateMachineAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var token = root.FindToken(diagnostic.Location.SourceSpan.Start);
        if (token.Parent is not { } function
            || function is not (MethodDeclarationSyntax or LocalFunctionStatementSyntax))
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null
            || UnnecessaryAsyncStateMachineShape.TryMatch(semanticModel, function, context.CancellationToken) is not { IsSoleStatement: true } match)
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Return the task directly and remove async",
            nameof(UnnecessaryAsyncStateMachineCodeFixProvider),
            cancellationToken => FixAsync(context.Document, match, cancellationToken));
    }

    private static async Task<Document> FixAsync(
        Document document,
        UnnecessaryAsyncStateMachineShape.Match match,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var function = match.Function;
        var updated = match.TerminalStatement is ExpressionStatementSyntax statement
            ? function.ReplaceNode(
                statement,
                SyntaxFactory.ParseStatement("return " + match.Inner.WithoutTrivia().ToFullString() + ";").WithTriviaFrom(statement))
            : function.ReplaceNode(match.AwaitExpression, match.Inner.WithTriviaFrom(match.AwaitExpression));

        return document.WithSyntaxRoot(root.ReplaceNode(function, RemoveAsyncModifier(updated)));
    }

    private static SyntaxNode RemoveAsyncModifier(SyntaxNode function)
    {
        return function switch
        {
            MethodDeclarationSyntax method => WithoutAsyncModifier(method),
            LocalFunctionStatementSyntax local => WithoutAsyncModifier(local),
            _ => function,
        };
    }

    private static MethodDeclarationSyntax WithoutAsyncModifier(MethodDeclarationSyntax method)
    {
        var (modifiers, returnType) = SplitAsyncModifier(method.Modifiers, method.ReturnType);
        return method.WithModifiers(modifiers).WithReturnType(returnType);
    }

    private static LocalFunctionStatementSyntax WithoutAsyncModifier(LocalFunctionStatementSyntax local)
    {
        var (modifiers, returnType) = SplitAsyncModifier(local.Modifiers, local.ReturnType);
        return local.WithModifiers(modifiers).WithReturnType(returnType);
    }

    private static (SyntaxTokenList Modifiers, TypeSyntax ReturnType) SplitAsyncModifier(SyntaxTokenList modifiers, TypeSyntax returnType)
    {
        var index = modifiers.IndexOf(SyntaxKind.AsyncKeyword);
        var asyncToken = modifiers[index];
        var remaining = modifiers.RemoveAt(index);

        var carried = index is 0 ? asyncToken.LeadingTrivia : SyntaxFactory.TriviaList();
        carried = carried.AddRange(asyncToken.TrailingTrivia.SkipWhile(static trivia => trivia.IsKind(SyntaxKind.WhitespaceTrivia)));

        if (carried.Count is 0)
        {
            return (remaining, returnType);
        }

        if (index < remaining.Count)
        {
            var next = remaining[index];
            var withTrivia = next.WithLeadingTrivia(carried.AddRange(next.LeadingTrivia));
            return (remaining.Replace(next, withTrivia), returnType);
        }

        return (remaining, returnType.WithLeadingTrivia(carried.AddRange(returnType.GetLeadingTrivia())));
    }
}
