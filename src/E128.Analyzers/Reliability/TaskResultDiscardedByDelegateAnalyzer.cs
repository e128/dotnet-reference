using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128280: Flags a non-async lambda or anonymous method that returns a generic task when the
///     converted delegate returns Task. The result value is discarded without a compiler warning.
///     Ported from AsyncFixer AsyncFixer06.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TaskResultDiscardedByDelegateAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128280";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Task result is discarded by the delegate conversion",
        "The delegate returns Task, so a generic task result is discarded. Use a delegate that returns the generic task type, or discard the result explicitly.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A non-async lambda or anonymous method that returns Task of a result type converts to a delegate that " +
        "returns Task. The conversion is legal, so the compiler reports no warning and the result is lost.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(
            AnalyzeAnonymousFunction,
            SyntaxKind.SimpleLambdaExpression,
            SyntaxKind.ParenthesizedLambdaExpression,
            SyntaxKind.AnonymousMethodExpression);
    }

    private static void AnalyzeAnonymousFunction(SyntaxNodeAnalysisContext context)
    {
        var anonymous = (AnonymousFunctionExpressionSyntax)context.Node;
        if (AnonymousFunctions.HasAsyncModifier(anonymous))
        {
            return;
        }

        if (!ConvertsToTaskReturningDelegate(anonymous, context))
        {
            return;
        }

        if (anonymous.Block is { } block)
        {
            ReportReturns(block, context);
            return;
        }

        if (anonymous.ExpressionBody is not { } body)
        {
            return;
        }

        ReportIfGenericTask(body, context);
    }

    private static bool ConvertsToTaskReturningDelegate(
        AnonymousFunctionExpressionSyntax anonymous,
        SyntaxNodeAnalysisContext context)
    {
        if (context.SemanticModel.GetTypeInfo(anonymous, context.CancellationToken).ConvertedType
            is not INamedTypeSymbol { TypeKind: TypeKind.Delegate } delegateType)
        {
            return false;
        }

        return delegateType.DelegateInvokeMethod is { } invoke
               && TaskTypes.IsNonGenericTask(invoke.ReturnType);
    }

    private static void ReportReturns(BlockSyntax block, SyntaxNodeAnalysisContext context)
    {
        foreach (var node in block.DescendantNodes(ShouldDescend))
        {
            if (node is ReturnStatementSyntax { Expression: { } expression })
            {
                ReportIfGenericTask(expression, context);
            }
        }
    }

    private static void ReportIfGenericTask(ExpressionSyntax expression, SyntaxNodeAnalysisContext context)
    {
        var type = context.SemanticModel.GetTypeInfo(expression, context.CancellationToken).Type;
        if (!TaskTypes.IsGenericTask(type))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, expression.GetLocation()));
    }

    private static bool ShouldDescend(SyntaxNode node)
    {
        return node is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax);
    }
}
