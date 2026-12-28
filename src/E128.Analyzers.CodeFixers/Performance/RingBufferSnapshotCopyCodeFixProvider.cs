using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(RingBufferSnapshotCopyCodeFixProvider))]
[Shared]
public sealed class RingBufferSnapshotCopyCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [RingBufferSnapshotCopyAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan) is not ForStatementSyntax loop
            || loop.ContainsDirectives)
        {
            return;
        }

        var rootAndModel = await FixSyntax.GetRootAndSemanticModelAsync(context.Document, context.CancellationToken).ConfigureAwait(false);
        if (rootAndModel is null)
        {
            return;
        }

        var semanticModel = rootAndModel.Value.SemanticModel;
        if (RingBufferSnapshotCopyAnalyzer.TryMatch(loop, semanticModel, context.CancellationToken) is not { } match)
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Copy ring-buffer segments with List<T>.CopyTo and Array.Reverse",
            nameof(RingBufferSnapshotCopyCodeFixProvider),
            _ => Task.FromResult(ApplyFix(context.Document, root, match)));
    }

    private static Document ApplyFix(
        Document document,
        SyntaxNode root,
        RingBufferSnapshotCopyMatch match)
    {
        var loop = match.Loop;
        var indent = FixSyntax.TrailingWhitespace(loop.GetLeadingTrivia()).ToString();
        var newline = LineBreak(loop);
        var startName = FixSyntax.UniqueName(loop.Parent ?? loop, "start");
        var firstCountName = FixSyntax.UniqueName(loop.Parent ?? loop, "first");
        var inner = indent + "    ";

        var text =
            "if (" + match.Bound + " > 0)" + newline
            + indent + "{" + newline
            + inner + "var " + startName + " = " + match.InitialBase + " - " + match.Bound + ";" + newline
            + inner + "if (" + startName + " >= 0)" + newline
            + inner + "{" + newline
            + inner + "    " + match.Source + ".CopyTo(" + startName + ", " + match.Target + ", 0, " + match.Bound + ");" + newline
            + inner + "}" + newline
            + inner + "else" + newline
            + inner + "{" + newline
            + inner + "    " + startName + " += " + match.Size + ";" + newline
            + inner + "    var " + firstCountName + " = " + match.Size + " - " + startName + ";" + newline
            + inner + "    " + match.Source + ".CopyTo(" + startName + ", " + match.Target + ", 0, " + firstCountName + ");" + newline
            + inner + "    " + match.Source + ".CopyTo(0, " + match.Target + ", " + firstCountName + ", " + match.Bound + " - " + firstCountName + ");" + newline
            + inner + "}" + newline
            + inner + "Array.Reverse(" + match.Target + ");" + newline
            + indent + "}";

        var replacement = SyntaxFactory.ParseStatement(text)
            .WithLeadingTrivia(loop.GetLeadingTrivia())
            .WithTrailingTrivia(loop.GetTrailingTrivia());
        var newRoot = root.ReplaceNode(loop, replacement);
        return document.WithSyntaxRoot(UsingDirectives.AddIfMissing(newRoot, "System"));
    }

    private static string LineBreak(SyntaxNode node)
    {
        foreach (var trivia in node.GetTrailingTrivia())
        {
            if (trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            {
                return trivia.ToString();
            }
        }

        foreach (var trivia in node.GetLeadingTrivia())
        {
            if (trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            {
                return trivia.ToString();
            }
        }

        return "\n";
    }
}
