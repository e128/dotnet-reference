using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class StoredExceptionRethrowAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128394";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Rethrow of a stored exception without ExceptionDispatchInfo",
        "'{0}' holds an exception that a catch clause stored, so this throw resets its stack trace; rethrow it with ExceptionDispatchInfo.Capture({0}).Throw()",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A throw statement with an operand starts a new stack trace at the throw site and discards the frames of " +
        "the original failure. CA2200 reports that for the catch variable inside its own catch clause. Code that " +
        "stores the exception in a local or a field, and throws it after the catch clause has ended, loses the same " +
        "frames while CA2200 stays silent. Use ExceptionDispatchInfo.Capture(saved).Throw() when you rethrow from " +
        "somewhere other than the handler.",
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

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
            var stores = new ConcurrentBag<(ISymbol Symbol, CatchClauseSyntax Clause, SyntaxNode Assignment)>();
            var throws = new ConcurrentBag<(ISymbol Symbol, SyntaxNode Throw)>();
            var writes = new ConcurrentBag<(ISymbol Symbol, SyntaxNode Assignment)>();

            start.RegisterSyntaxNodeAction(
                nodeContext => RecordStore(nodeContext, stores, writes),
                SyntaxKind.SimpleAssignmentExpression,
                SyntaxKind.CoalesceAssignmentExpression);
            start.RegisterSyntaxNodeAction(
                nodeContext => RecordThrow(nodeContext, throws),
                SyntaxKind.ThrowStatement,
                SyntaxKind.ThrowExpression);
            start.RegisterCompilationEndAction(endContext => Report(endContext, stores, throws, writes));
        });
    }

    private static void RecordStore(
        SyntaxNodeAnalysisContext context,
        ConcurrentBag<(ISymbol Symbol, CatchClauseSyntax Clause, SyntaxNode Assignment)> stores,
        ConcurrentBag<(ISymbol Symbol, SyntaxNode Assignment)> writes)
    {
        var assignment = (AssignmentExpressionSyntax)context.Node;
        var model = context.SemanticModel;
        var cancellationToken = context.CancellationToken;
        if (GetStoredSymbol(assignment.Left, model, cancellationToken) is not { } target)
        {
            return;
        }

        writes.Add((target, assignment));
        if (!assignment.Ancestors().Any(static ancestor => ancestor is CatchClauseSyntax)
            || ExpressionUnwrapper.ParenthesesAndCasts(assignment.Right) is not IdentifierNameSyntax source
            || model.GetSymbolInfo(source, cancellationToken).Symbol is not ILocalSymbol local
            || local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellationToken) is not CatchDeclarationSyntax { Parent: CatchClauseSyntax owner }
            || !IsInside(assignment, owner))
        {
            return;
        }

        stores.Add((target, owner, assignment));
    }

    private static void RecordThrow(SyntaxNodeAnalysisContext context, ConcurrentBag<(ISymbol Symbol, SyntaxNode Throw)> throws)
    {
        var expression = context.Node switch
        {
            ThrowStatementSyntax statement => statement.Expression,
            ThrowExpressionSyntax throwExpression => throwExpression.Expression,
            _ => null,
        };

        if (expression is null
            || GetStoredSymbol(expression, context.SemanticModel, context.CancellationToken) is not { } symbol)
        {
            return;
        }

        throws.Add((symbol, context.Node));
    }

    private static void Report(
        CompilationAnalysisContext context,
        ConcurrentBag<(ISymbol Symbol, CatchClauseSyntax Clause, SyntaxNode Assignment)> stores,
        ConcurrentBag<(ISymbol Symbol, SyntaxNode Throw)> throws,
        ConcurrentBag<(ISymbol Symbol, SyntaxNode Assignment)> writes)
    {
        if (stores.IsEmpty || throws.IsEmpty)
        {
            return;
        }

        var clauses = stores
            .GroupBy(static store => store.Symbol, SymbolEqualityComparer.Default)
            .ToDictionary(
                static group => group.Key,
                static group => group.Select(static store => (store.Clause, store.Assignment)).ToList(),
                SymbolEqualityComparer.Default);

        foreach (var (symbol, node) in throws)
        {
            if (!clauses.TryGetValue(symbol, out var storing))
            {
                continue;
            }

            foreach (var (clause, assignment) in storing)
            {
                if (!IsInside(node, clause) && !OverwrittenBetween(symbol, assignment, node, writes))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Rule,
                        node.GetLocation(),
                        symbol.Name));
                    break;
                }
            }
        }
    }

    private static bool OverwrittenBetween(
        ISymbol symbol,
        SyntaxNode store,
        SyntaxNode throwNode,
        ConcurrentBag<(ISymbol Symbol, SyntaxNode Assignment)> writes)
    {
        foreach (var (writeSymbol, assignment) in writes)
        {
            if (SymbolEqualityComparer.Default.Equals(writeSymbol, symbol)
                && assignment.SyntaxTree == throwNode.SyntaxTree
                && assignment.SyntaxTree == store.SyntaxTree
                && !ReferenceEquals(assignment, store)
                && assignment.SpanStart > store.SpanStart
                && assignment.SpanStart < throwNode.SpanStart)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsInside(SyntaxNode node, SyntaxNode container)
    {
        return node.SyntaxTree == container.SyntaxTree && container.Span.Contains(node.Span);
    }

    private static ISymbol? GetStoredSymbol(ExpressionSyntax expression, SemanticModel model, CancellationToken cancellationToken)
    {
        while (true)
        {
            expression = ExpressionUnwrapper.ParenthesesAndCasts(expression);
            if (expression is PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } postfix)
            {
                expression = postfix.Operand;
                continue;
            }

            break;
        }

        if (expression is MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } access)
        {
            expression = access.Name;
        }

        if (expression is not IdentifierNameSyntax)
        {
            return null;
        }

        return model.GetSymbolInfo(expression, cancellationToken).Symbol switch
        {
            ILocalSymbol local => local,
            IFieldSymbol field => field.OriginalDefinition,
            _ => null,
        };
    }
}
