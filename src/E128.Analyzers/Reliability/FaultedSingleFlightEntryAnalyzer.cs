using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class FaultedSingleFlightEntryAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128427";

    private const string TrySetExceptionName = "TrySetException";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Faulted single-flight entry stays in the map",
        "Faulted single-flight entry stays in '{0}'; remove it before completing the task with an exception",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeCatch, SyntaxKind.CatchClause);
    }

    private static void AnalyzeCatch(SyntaxNodeAnalysisContext context)
    {
        var catchClause = (CatchClauseSyntax)context.Node;
        var model = context.SemanticModel;
        var token = context.CancellationToken;
        if (!Rethrows(catchClause)
            || DeclaresFailureMemoization(catchClause, model, token))
        {
            return;
        }

        foreach (var node in SyntaxBoundary.DescendantsOutsideNestedFunctions(catchClause.Block))
        {
            if (node is not InvocationExpressionSyntax invocation
                || !string.Equals(
                    InvocationNames.GetName(invocation),
                    TrySetExceptionName,
                    StringComparison.Ordinal)
                || SingleFlightEntryAnalysis.FindEntry(invocation, model, token) is not { } entry
                || SingleFlightEntryCatchAnalysis.CatchRemovesEntry(catchClause, entry.Map, model, token))
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                Rule,
                invocation.GetLocation(),
                entry.Map.Name));
        }
    }

    private static bool Rethrows(CatchClauseSyntax catchClause)
    {
        foreach (var node in SyntaxBoundary.DescendantsOutsideNestedFunctions(catchClause.Block))
        {
            if (node is ThrowStatementSyntax)
            {
                return true;
            }
        }

        return false;
    }

    private static bool DeclaresFailureMemoization(
        CatchClauseSyntax catchClause,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return HasMemoComment(catchClause.GetLeadingTrivia())
               || HasMemoComment(catchClause.DescendantTrivia())
               || EnclosingMethodName(catchClause, model, cancellationToken) is { } name
               && name.IndexOf("memoize", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static bool HasMemoComment(IEnumerable<SyntaxTrivia> trivia)
    {
        foreach (var item in trivia)
        {
            if ((item.IsKind(SyntaxKind.SingleLineCommentTrivia)
                 || item.IsKind(SyntaxKind.MultiLineCommentTrivia))
                && item.ToString().IndexOf("memo", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    private static string? EnclosingMethodName(
        CatchClauseSyntax catchClause,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        for (var current = catchClause.Parent; current is not null; current = current.Parent)
        {
            if (current is MethodDeclarationSyntax or LocalFunctionStatementSyntax)
            {
                return model.GetDeclaredSymbol(current, cancellationToken) is IMethodSymbol method
                    ? method.Name
                    : null;
            }
        }

        return null;
    }
}
