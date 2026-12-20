using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace E128.Analyzers.Performance;

/// <summary>
///     Code fix for E128135: replaces the reduction loop with one
///     <c lang="csharp">TensorPrimitives</c> call.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ManualSpanSumCodeFixProvider))]
[Shared]
public sealed class ManualSpanSumCodeFixProvider : E128CodeFixProviderBase
{
    private const string TensorsNamespace = "System.Numerics.Tensors";

    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [ManualSpanSumAnalyzer.DiagnosticId];

    /// <inheritdoc />
    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var loop = root.FindNode(context.Diagnostics[0].Location.SourceSpan, getInnermostNodeForTie: true)
            .AncestorsAndSelf()
            .OfType<ForEachStatementSyntax>()
            .FirstOrDefault();

        if (loop is null
            || !ManualSpanSumAnalyzer.TryMatchLoop(loop, out var operation, out var accumulatorName))
        {
            return Task.CompletedTask;
        }

        CodeFixRegistration.Register(
            context,
            context.Diagnostics[0],
            "Use TensorPrimitives",
            ManualSpanSumAnalyzer.DiagnosticId,
            ct => ApplyFixAsync(context.Document, context.Diagnostics[0].Location.SourceSpan, operation, accumulatorName, ct));

        return Task.CompletedTask;
    }

    private static async Task<Document> ApplyFixAsync(
        Document document,
        TextSpan span,
        SpanOperation operation,
        string accumulatorName,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        var semanticModel = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        var loop = root?.FindNode(span, getInnermostNodeForTie: true)
            .AncestorsAndSelf()
            .OfType<ForEachStatementSyntax>()
            .FirstOrDefault();

        if (root is null || semanticModel is null || loop is null)
        {
            return document;
        }

        var sourceBinding = operation is SpanOperation.Average ? UniqueName(root, "__source") : null;
        var call = BuildCall(operation, loop.Expression, sourceBinding);

        if (operation is not SpanOperation.Sum
            && loop.Parent is BlockSyntax block
            && ManualSpanSumAnalyzer.FindAccumulatorDeclaration(
                loop,
                accumulatorName,
                semanticModel,
                cancellationToken) is { } declarator
            && ReplaceInitializer(
                root,
                block,
                loop,
                declarator,
                call,
                sourceBinding,
                loop.Expression) is { } replacedRoot)
        {
            return document.WithSyntaxRoot(replacedRoot);
        }

        var replacement = BuildReplacement(operation, accumulatorName, call, loop, sourceBinding);

        return await FixSyntax.ReplaceLoopAsync(
            document,
            loop,
            replacement,
            TensorsNamespace,
            cancellationToken).ConfigureAwait(false);
    }

    private static string BuildCall(SpanOperation operation, ExpressionSyntax source, string? sourceBinding)
    {
        var sourceText = source.WithoutTrivia().ToFullString();
        if (operation is not SpanOperation.Average)
        {
            return "TensorPrimitives." + SpanOperationNames.TensorPrimitivesMember(operation) + "(" + sourceText + ")";
        }

        var binding = sourceBinding ?? "__source";
        return binding + ".Length is 0 ? 0 : TensorPrimitives.Average(" + binding + ")";
    }

    private static StatementSyntax BuildReplacement(
        SpanOperation operation,
        string accumulatorName,
        string call,
        ForEachStatementSyntax loop,
        string? sourceBinding)
    {
        if (operation is SpanOperation.Average && sourceBinding is not null)
        {
            var declaration = SyntaxFactory.ParseStatement(
                "var " + sourceBinding + " = " + loop.Expression.WithoutTrivia().ToFullString() + ";");
            var assignment = SyntaxFactory.ParseStatement(accumulatorName + " = " + call + ";");
            return SyntaxFactory.Block(declaration, assignment);
        }

        return SyntaxFactory.ParseStatement(
            accumulatorName + (operation is SpanOperation.Sum ? " += " : " = ") + call + ";");
    }

    private static string UniqueName(SyntaxNode root, string baseName)
    {
        var taken = new HashSet<string>(
            root.DescendantTokens()
                .Where(static token => token.IsKind(SyntaxKind.IdentifierToken))
                .Select(static token => token.ValueText),
            StringComparer.Ordinal);

        var name = baseName;
        if (!taken.Contains(name))
        {
            return name;
        }

        var suffix = 2;
        do
        {
            name = baseName + suffix.ToString(CultureInfo.InvariantCulture);
            suffix++;
        }
        while (taken.Contains(name));

        return name;
    }

    private static SyntaxNode? ReplaceInitializer(
        SyntaxNode root,
        BlockSyntax block,
        ForEachStatementSyntax loop,
        VariableDeclaratorSyntax declarator,
        string call,
        string? sourceBinding,
        ExpressionSyntax source)
    {
        if (declarator.Initializer is null
            || declarator.Parent?.Parent is not LocalDeclarationStatementSyntax declarationStatement)
        {
            return null;
        }

        var initializer = SyntaxFactory.ParseExpression(call).WithTriviaFrom(declarator.Initializer.Value);
        var updatedStatement = declarationStatement.ReplaceNode(declarator.Initializer.Value, initializer);

        var statements = new List<StatementSyntax>(block.Statements.Count);
        var loopRemoved = false;
        var declarationUpdated = false;
        foreach (var statement in block.Statements)
        {
            if (statement.Span == loop.Span)
            {
                loopRemoved = true;
                continue;
            }

            if (statement.Span == declarationStatement.Span)
            {
                if (sourceBinding is not null)
                {
                    statements.Add(BuildSourceDeclaration(declarationStatement, sourceBinding, source));
                }

                statements.Add(updatedStatement);
                declarationUpdated = true;
                continue;
            }

            statements.Add(statement);
        }

        if (!loopRemoved || !declarationUpdated)
        {
            return null;
        }

        var newBlock = block.WithStatements(SyntaxFactory.List(statements));
        var newRoot = root.ReplaceNode(block, newBlock);

        return UsingDirectives.AddIfMissing(newRoot, TensorsNamespace);
    }

    private static StatementSyntax BuildSourceDeclaration(
        LocalDeclarationStatementSyntax anchor,
        string bindingName,
        ExpressionSyntax source)
    {
        return SyntaxFactory.ParseStatement(
                "var " + bindingName + " = " + source.WithoutTrivia().ToFullString() + ";")
            .WithLeadingTrivia(anchor.GetLeadingTrivia())
            .WithTrailingTrivia(anchor.GetTrailingTrivia());
    }
}
