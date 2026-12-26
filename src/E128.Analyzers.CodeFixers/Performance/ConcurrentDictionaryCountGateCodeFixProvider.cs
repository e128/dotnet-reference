using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ConcurrentDictionaryCountGateCodeFixProvider))]
[Shared]
public sealed class ConcurrentDictionaryCountGateCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds => [ConcurrentDictionaryCountGateAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var gate = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        if (gate is ParenthesizedExpressionSyntax || FindTopAnd(gate) is not { } chain)
        {
            return Task.CompletedTask;
        }

        var operands = new List<ExpressionSyntax>();
        ConcurrentDictionaryCountGateAnalyzer.FlattenAnd(chain, operands);
        var remaining = new List<ExpressionSyntax>(operands.Count);
        foreach (var operand in operands)
        {
            if (!ReferenceEquals(operand, gate) && operand.Span != gate.Span)
            {
                remaining.Add(operand);
            }
        }

        if (remaining.Count is 0 || remaining.Count == operands.Count)
        {
            return Task.CompletedTask;
        }

        var replacement = remaining[0].WithoutTrailingTrivia();
        for (var i = 1; i < remaining.Count; i++)
        {
            var token = SyntaxFactory.Token(SyntaxKind.AmpersandAmpersandToken)
                .WithLeadingTrivia(SyntaxFactory.Space)
                .WithTrailingTrivia(SyntaxFactory.Space);
            replacement = SyntaxFactory.BinaryExpression(
                SyntaxKind.LogicalAndExpression,
                replacement,
                token,
                remaining[i].WithoutTrivia());
        }

        var changed = context.Document.WithSyntaxRoot(root.ReplaceNode(chain, replacement));
        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Drop the Count or IsEmpty gate",
            nameof(ConcurrentDictionaryCountGateCodeFixProvider),
            _ => Task.FromResult(changed));
        return Task.CompletedTask;
    }

    private static BinaryExpressionSyntax? FindTopAnd(SyntaxNode gate)
    {
        var current = gate.Parent;
        BinaryExpressionSyntax? found = null;
        while (current is not null)
        {
            if (current is BinaryExpressionSyntax binary && binary.IsKind(SyntaxKind.LogicalAndExpression))
            {
                found = binary;
            }
            else if (current is not (ParenthesizedExpressionSyntax or BinaryExpressionSyntax))
            {
                break;
            }

            current = current.Parent;
        }

        return found;
    }
}
