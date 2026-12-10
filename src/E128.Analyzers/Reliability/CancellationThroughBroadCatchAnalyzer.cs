using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128330: A broad catch converts cancellation into an ordinary failure. Ported from
///     Meridian.Analyzer MER0045.
/// </summary>
/// <remarks>
///     The rule reads a catch-all clause around an awaited call that receives a cancellation
///     token. A preceding cancellation catch, a filter that excludes the exception, or a
///     rethrow keeps cancellation observable and clears the report.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CancellationThroughBroadCatchAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128330";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Broad catch converts cancellation into a failure",
        "The catch swallows OperationCanceledException",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Preserve OperationCanceledException with a rethrow, a filter, or a preceding cancellation catch.");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(static start =>
        {
            var exceptionType = start.Compilation.GetTypeByMetadataName("System.Exception");
            var cancellationType = start.Compilation.GetTypeByMetadataName(
                "System.OperationCanceledException");
            var tokenType = start.Compilation.GetTypeByMetadataName(
                "System.Threading.CancellationToken");
            if (exceptionType is null || cancellationType is null || tokenType is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeCatch(nodeContext, exceptionType, cancellationType, tokenType),
                SyntaxKind.CatchClause);
        });
    }

    private static void AnalyzeCatch(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol exceptionType,
        INamedTypeSymbol cancellationType,
        INamedTypeSymbol tokenType)
    {
        var clause = (CatchClauseSyntax)context.Node;
        if (clause.Filter is not null
            || !CatchesBroadException(clause, context, exceptionType)
            || HasPrecedingCancellationCatch(clause, context, cancellationType)
            || Rethrows(clause)
            || !AwaitsWorkWithToken(clause, context, tokenType))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, clause.CatchKeyword.GetLocation()));
    }

    private static bool CatchesBroadException(
        CatchClauseSyntax clause,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol exceptionType)
    {
        if (clause.Declaration?.Type is not { } type)
        {
            return true;
        }

        return SymbolEqualityComparer.Default.Equals(
            context.SemanticModel.GetTypeInfo(type, context.CancellationToken).Type,
            exceptionType);
    }

    private static bool HasPrecedingCancellationCatch(
        CatchClauseSyntax clause,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol cancellationType)
    {
        if (clause.Parent is not TryStatementSyntax statement)
        {
            return false;
        }

        foreach (var earlier in statement.Catches)
        {
            if (earlier == clause)
            {
                break;
            }

            if (earlier.Declaration?.Type is { } type
                && SymbolEqualityComparer.Default.Equals(
                    context.SemanticModel.GetTypeInfo(type, context.CancellationToken).Type,
                    cancellationType)
                && Rethrows(earlier))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Rethrows(CatchClauseSyntax clause)
    {
        return clause.Block.DescendantNodes().OfType<ThrowStatementSyntax>().Any();
    }

    private static bool AwaitsWorkWithToken(
        CatchClauseSyntax clause,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol tokenType)
    {
        if (clause.Parent is not TryStatementSyntax statement)
        {
            return false;
        }

        foreach (var awaitExpression in statement.Block.DescendantNodes().OfType<AwaitExpressionSyntax>())
        {
            if (awaitExpression.Expression is not InvocationExpressionSyntax invocation)
            {
                continue;
            }

            foreach (var argument in invocation.ArgumentList.Arguments)
            {
                if (SymbolEqualityComparer.Default.Equals(
                        context.SemanticModel.GetTypeInfo(argument.Expression, context.CancellationToken).Type,
                        tokenType))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
