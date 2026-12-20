using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(CommonPrefixLengthLoopCodeFixProvider))]
[Shared]
public sealed class CommonPrefixLengthLoopCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [CommonPrefixLengthLoopAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan) is not WhileStatementSyntax whileStatement)
        {
            return;
        }

        var rootAndModel = await FixSyntax.GetRootAndSemanticModelAsync(context.Document, context.CancellationToken).ConfigureAwait(false);
        if (rootAndModel is null)
        {
            return;
        }

        var semanticModel = rootAndModel.Value.SemanticModel;
        if (CommonPrefixLengthLoopAnalyzer.TryMatch(whileStatement, semanticModel, context.CancellationToken) is not { } match
            || !CommonPrefixLengthLoopAnalyzer.HasRemedy(semanticModel.Compilation))
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Use MemoryExtensions.CommonPrefixLength",
            nameof(CommonPrefixLengthLoopCodeFixProvider),
            _ => Task.FromResult(ApplyFix(context.Document, root, whileStatement, match)));
    }

    private static Document ApplyFix(
        Document document,
        SyntaxNode root,
        WhileStatementSyntax whileStatement,
        CommonPrefixLengthLoopAnalyzer.PrefixMatch match)
    {
        var left = OperandText(match.Left, match.LeftIsString);
        var right = OperandText(match.Right, match.RightIsString);
        var text = match.IndexName + " = MemoryExtensions.CommonPrefixLength("
                   + left + ", " + right + ");";
        var replacement = SyntaxFactory.ParseStatement(text).WithTriviaFrom(whileStatement);
        var newRoot = root.ReplaceNode(whileStatement, replacement);
        return document.WithSyntaxRoot(UsingDirectives.AddIfMissing(newRoot, "System"));
    }

    private static string OperandText(ExpressionSyntax operand, bool isString)
    {
        if (!isString)
        {
            return operand.ToString();
        }

        return FixSyntax.ParenthesizeIfNeeded(operand).ToFullString() + ".AsSpan()";
    }
}
