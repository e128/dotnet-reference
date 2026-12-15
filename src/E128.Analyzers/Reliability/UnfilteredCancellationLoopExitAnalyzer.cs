using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Reports a cancellation catch clause without a <see langword="when" /> filter inside a loop when the
///     catch body leaves the loop iteration or the method with <see langword="break" />, <see langword="continue" />,
///     or <see langword="return" />. A timeout cancellation and a caller cancellation then look the same.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnfilteredCancellationLoopExitAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128368";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Unfiltered cancellation catch exits the loop",
        "A cancellation catch without a filter exits the loop on any timeout; handle the caller token or rethrow",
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
        context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.CatchClause);
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        var catchClause = (CatchClauseSyntax)context.Node;

        if (catchClause.Filter is not null || catchClause.Declaration is not { } declaration)
        {
            return;
        }

        if (!IsInsideLoop(catchClause))
        {
            return;
        }

        var caught = context.SemanticModel.GetTypeInfo(declaration.Type, context.CancellationToken).Type;
        if (!IsCancellationException(caught) || !ExitsWithoutRethrow(catchClause))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, catchClause.CatchKeyword.GetLocation()));
    }

    private static bool IsCancellationException(ITypeSymbol? type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (TypeSymbols.IsNamed(current, "OperationCanceledException", "System"))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsInsideLoop(SyntaxNode node)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (current is ForStatementSyntax or CommonForEachStatementSyntax or WhileStatementSyntax or DoStatementSyntax)
            {
                return true;
            }

            if (current is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax or MemberDeclarationSyntax)
            {
                return false;
            }
        }

        return false;
    }

    private static bool ExitsWithoutRethrow(CatchClauseSyntax catchClause)
    {
        var exits = false;
        foreach (var node in catchClause.Block.DescendantNodes(
                     static child => child is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)))
        {
            if (node is ThrowStatementSyntax { Expression: null })
            {
                return false;
            }

            if (node is ReturnStatementSyntax
                || (node is BreakStatementSyntax or ContinueStatementSyntax
                    && TargetsEnclosingLoop(node, catchClause)))
            {
                exits = true;
            }
        }

        return exits;
    }

    private static bool TargetsEnclosingLoop(SyntaxNode jump, CatchClauseSyntax catchClause)
    {
        var isBreak = jump is BreakStatementSyntax;
        for (var current = jump.Parent; current is not null && current != catchClause; current = current.Parent)
        {
            if (current is ForStatementSyntax or CommonForEachStatementSyntax or WhileStatementSyntax or DoStatementSyntax
                || (isBreak && current is SwitchStatementSyntax))
            {
                return false;
            }
        }

        return true;
    }
}
