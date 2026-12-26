using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ProcessKillCatchCodeFixProvider))]
[Shared]
public sealed class ProcessKillCatchCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds => [ProcessKillCatchAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        if (node.FirstAncestorOrSelf<CatchClauseSyntax>() is not { Filter: { } filter } catchClause)
        {
            return;
        }

        var unwrapped = ExpressionUnwrapper.Parentheses(filter.FilterExpression);
        if (unwrapped is not (IsPatternExpressionSyntax or BinaryExpressionSyntax))
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null
            || !ProcessKillCatchAnalyzer.TryGetMissing(catchClause, semanticModel, context.CancellationToken, out var missing))
        {
            return;
        }

        if (TryBuildReplacement(unwrapped, missing) is not { } replacement)
        {
            return;
        }

        var newCatchClause = catchClause.WithFilter(filter.WithFilterExpression(replacement));
        var changed = context.Document.WithSyntaxRoot(root.ReplaceNode(catchClause, newCatchClause));
        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Add the missing exception types to the catch filter",
            nameof(ProcessKillCatchCodeFixProvider),
            _ => Task.FromResult(changed));
    }

    private static IsPatternExpressionSyntax? TryBuildReplacement(ExpressionSyntax unwrapped, ImmutableArray<string> missing)
    {
        if (unwrapped is BinaryExpressionSyntax binary && binary.IsKind(SyntaxKind.IsExpression))
        {
            PatternSyntax pattern = SyntaxFactory.ConstantPattern(binary.Right.WithoutTrivia());
            foreach (var shortName in missing)
            {
                pattern = OrTypePattern(pattern, shortName);
            }

            return SyntaxFactory.IsPatternExpression(binary.Left.WithoutTrivia(), pattern).WithTriviaFrom(unwrapped);
        }

        if (unwrapped is IsPatternExpressionSyntax isPattern && IsPositivePattern(isPattern.Pattern))
        {
            var pattern = isPattern.Pattern;
            foreach (var shortName in missing)
            {
                pattern = OrTypePattern(pattern, shortName);
            }

            return isPattern.WithPattern(pattern);
        }

        return null;
    }

    private static BinaryPatternSyntax OrTypePattern(PatternSyntax left, string shortName)
    {
        var typePattern = SyntaxFactory.ConstantPattern(
            SyntaxFactory.IdentifierName(shortName));
        return SyntaxFactory.BinaryPattern(
            SyntaxKind.OrPattern,
            left,
            SyntaxFactory.Token(SyntaxKind.OrKeyword).WithLeadingTrivia(SyntaxFactory.Space).WithTrailingTrivia(SyntaxFactory.Space),
            typePattern);
    }

    private static bool IsPositivePattern(PatternSyntax pattern)
    {
        var pending = new Stack<PatternSyntax>();
        pending.Push(pattern);
        while (pending.Count > 0)
        {
            switch (pending.Pop())
            {
                case TypePatternSyntax or DeclarationPatternSyntax or ConstantPatternSyntax:
                    break;
                case BinaryPatternSyntax binary:
                    pending.Push(binary.Right);
                    pending.Push(binary.Left);
                    break;
                case ParenthesizedPatternSyntax parenthesized:
                    pending.Push(parenthesized.Pattern);
                    break;
                default:
                    return false;
            }
        }

        return true;
    }
}
