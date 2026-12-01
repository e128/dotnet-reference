using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Code fix for E128269: inserts a syntax tree comparison as the first statement of the
///     <c lang="csharp">foreach</c> loop over <c lang="csharp">DeclaringSyntaxReferences</c>. The
///     loop skips a reference from another tree. The fix registers only when the analyzer
///     found one model expression, so the index and <c lang="csharp">First</c> shapes get no fix.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(CrossTreeSemanticModelCodeFixProvider))]
[Shared]
public sealed class CrossTreeSemanticModelCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [CrossTreeSemanticModelAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (!diagnostic.Properties.TryGetValue(CrossTreeSemanticModelAnalyzer.ModelExpressionKey, out var modelExpression)
            || !diagnostic.Properties.TryGetValue(CrossTreeSemanticModelAnalyzer.ReferenceVariableKey, out var variable)
            || string.IsNullOrEmpty(modelExpression)
            || string.IsNullOrEmpty(variable))
        {
            return Task.CompletedTask;
        }

        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        var loop = node.AncestorsAndSelf()
            .OfType<ForEachStatementSyntax>()
            .FirstOrDefault(candidate => string.Equals(candidate.Identifier.ValueText, variable, System.StringComparison.Ordinal));

        if (loop is null)
        {
            return Task.CompletedTask;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Skip references from another syntax tree",
            nameof(CrossTreeSemanticModelCodeFixProvider),
            _ => Task.FromResult(context.Document.WithSyntaxRoot(
                root.ReplaceNode(loop, AddGuard(loop, variable!, modelExpression!)))));

        return Task.CompletedTask;
    }

    private static ForEachStatementSyntax AddGuard(ForEachStatementSyntax loop, string variable, string modelExpression)
    {
        var lineBreak = FirstLineBreak(loop);
        var guard = SyntaxFactory.ParseStatement(
                $"if ({variable}.SyntaxTree != {modelExpression}.SyntaxTree){lineBreak}{{{lineBreak}continue;{lineBreak}}}")
            .WithTrailingTrivia(SyntaxFactory.EndOfLine(lineBreak), SyntaxFactory.EndOfLine(lineBreak))
            .WithAdditionalAnnotations(Formatter.Annotation);

        var body = loop.Statement is BlockSyntax block
            ? block.WithStatements(block.Statements.Insert(0, guard))
            : SyntaxFactory.Block(guard, loop.Statement.WithoutLeadingTrivia())
                .WithAdditionalAnnotations(Formatter.Annotation);

        return loop.WithStatement(body);
    }

    private static string FirstLineBreak(SyntaxNode node)
    {
        foreach (var trivia in node.DescendantTrivia())
        {
            if (trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            {
                return trivia.ToString();
            }
        }

        return "\n";
    }
}
