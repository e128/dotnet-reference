using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

/// <summary>
///     Code fix for E128255: rewrites the element-wise loop as a <c lang="csharp">TensorPrimitives</c>
///     call.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ManualSpanElementwiseCodeFixProvider))]
[Shared]
public sealed class ManualSpanElementwiseCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [ManualSpanElementwiseAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);

        if (node is not ForStatementSyntax forStatement)
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);

        if (semanticModel is null
            || ManualSpanElementwiseAnalyzer.TryCreateContext(semanticModel.Compilation) is not { } elementwise
            || ManualSpanElementwiseAnalyzer.TryMatch(forStatement, semanticModel, elementwise, context.CancellationToken)
            is not { } match)
        {
            return;
        }

        if (!AreArrays(semanticModel, match, context.CancellationToken))
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Use TensorPrimitives." + match.Operation,
            nameof(ManualSpanElementwiseCodeFixProvider),
            cancellationToken => ReplaceAsync(context.Document, forStatement, match, cancellationToken));
    }

    private static async Task<Document> ReplaceAsync(
        Document document,
        ForStatementSyntax forStatement,
        ManualSpanElementwiseAnalyzer.ElementwiseMatch match,
        CancellationToken cancellationToken)
    {
        var replaced = await FixSyntax.ReplaceLoopAsync(
            document,
            forStatement,
            SyntaxFactory.ParseStatement(BuildStatement(match)),
            "System.Numerics.Tensors",
            cancellationToken).ConfigureAwait(false);

        if (await replaced.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false) is not { } root)
        {
            return replaced;
        }

        return replaced.WithSyntaxRoot(UsingDirectives.AddIfMissing(root, "System"));
    }

    private static bool AreArrays(
        SemanticModel semanticModel,
        ManualSpanElementwiseAnalyzer.ElementwiseMatch match,
        CancellationToken cancellationToken)
    {
        if (semanticModel.GetTypeInfo(match.Destination, cancellationToken).Type is not IArrayTypeSymbol)
        {
            return false;
        }

        foreach (var source in match.Sources)
        {
            if (semanticModel.GetTypeInfo(source, cancellationToken).Type is not IArrayTypeSymbol)
            {
                return false;
            }
        }

        return true;
    }

    private static string BuildStatement(ManualSpanElementwiseAnalyzer.ElementwiseMatch match)
    {
        var destination = match.Destination.ToString();

        return match.Shape switch
        {
            ManualSpanElementwiseAnalyzer.ElementwiseShape.Binary => BuildBinaryStatement(match, destination),
            ManualSpanElementwiseAnalyzer.ElementwiseShape.Clamp => BuildClampStatement(match, destination),
            ManualSpanElementwiseAnalyzer.ElementwiseShape.Round => BuildClampStatement(match, destination),
            ManualSpanElementwiseAnalyzer.ElementwiseShape.Unary => BuildUnaryStatement(match, destination),
            _ => BuildUnaryStatement(match, destination)
        };
    }

    private static string BuildBinaryStatement(
        ManualSpanElementwiseAnalyzer.ElementwiseMatch match,
        string destination)
    {
        var first = match.Sources[0].ToString();
        var second = match.Sources[1].ToString();
        return match.LengthDriverIndex is 0
            ? "TensorPrimitives." + match.Operation + "(" + first + ", " + second
              + ".AsSpan(0, " + first + ".Length), " + destination + ");"
            : "TensorPrimitives." + match.Operation + "(" + first + ".AsSpan(0, " + second
              + ".Length), " + second + ", " + destination + ");";
    }

    private static string BuildUnaryStatement(
        ManualSpanElementwiseAnalyzer.ElementwiseMatch match,
        string destination)
    {
        var source = match.Sources[0].ToString();
        return "TensorPrimitives." + match.Operation + "(" + source + ", " + destination + ");";
    }

    private static string BuildClampStatement(
        ManualSpanElementwiseAnalyzer.ElementwiseMatch match,
        string destination)
    {
        var source = match.Sources[0].ToString();
        var minimum = match.Scalars[0].ToString();
        var maximum = match.Scalars[1].ToString();
        return "TensorPrimitives." + match.Operation + "(" + source + ", " + minimum
            + ", " + maximum + ", " + destination + ");";
    }
}
