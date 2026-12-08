using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128318: Flags an expression statement that drops an awaitable result in a function that is not
///     async. The compiler warns about the same call in an async function (CS4014), so this rule covers
///     the synchronous remainder. Parity with Microsoft.VisualStudio.Threading.Analyzers 18.12.1 VSTHRD110,
///     except that a dropped awaitable in an expression-bodied lambda stays with MA0134.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnobservedAwaitableCallAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128318";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Observe the result of async calls",
        "The awaitable result of this call is dropped. Await it, return it, or store it so a failure is observed.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A call that returns an awaitable does not finish its work before it returns, and an exception that it " +
        "throws goes unobserved when the caller drops the result. In a function that is not async, assign the " +
        "result, return it, pass it on, or wait for it with JoinableTaskFactory.Run.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeExpressionStatement, SyntaxKind.ExpressionStatement);
    }

    private static void AnalyzeExpressionStatement(SyntaxNodeAnalysisContext context)
    {
        var statement = (ExpressionStatementSyntax)context.Node;
        var dropped = GetDroppedCall(statement.Expression);
        if (dropped is null
            || ThreadingRuleScopes.HasAsyncModifier(ThreadingRuleScopes.FindEnclosingFunction(statement)))
        {
            return;
        }

        if (!ThreadingRuleSymbols.IsAwaitable(
                context.SemanticModel.GetTypeInfo(statement.Expression, context.CancellationToken).Type))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, dropped.GetLocation()));
    }

    private static InvocationExpressionSyntax? GetDroppedCall(ExpressionSyntax expression)
    {
        return expression switch
        {
            InvocationExpressionSyntax invocation => invocation,
            ConditionalAccessExpressionSyntax { WhenNotNull: InvocationExpressionSyntax whenNotNull } => whenNotNull,
            _ => null,
        };
    }
}
