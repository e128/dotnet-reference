using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128317: Flags a main-thread assertion in an async or Task-returning function. The function can
///     switch to the main thread itself, so an assertion only pushes the threading burden onto every caller.
///     Parity with Microsoft.VisualStudio.Threading.Analyzers 18.12.1 VSTHRD109. A
///     <c lang="csharp">vs-threading.MainThreadAssertingMethods.txt</c> file adds assertion methods.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ThreadAssertionInAsyncMethodAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128317";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Switch instead of assert in async methods",
        "The async function asserts its thread with '{0}'. Switch to the main thread with SwitchToMainThreadAsync instead.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "An async function can switch to the thread it needs. An assertion makes every caller prove the right " +
        "thread first, which defeats the point of an async API. Await SwitchToMainThreadAsync at the top of the " +
        "function.");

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
            var configured = ThreadingRuleConfig.Read(
                start.Options,
                ThreadingRuleConfig.MainThreadAssertingMethods,
                start.CancellationToken);
            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, configured),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, ThreadingRuleConfig configured)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || !ThreadingRuleAssertions.IsAssertion(method, configured)
            || !ThreadingRuleScopes.IsAsyncOrTaskReturning(
                invocation,
                context.SemanticModel,
                context.CancellationToken,
                out _))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, GetNameLocation(invocation), method.Name));
    }

    private static Location GetNameLocation(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax access => access.Name.GetLocation(),
            MemberBindingExpressionSyntax binding => binding.Name.GetLocation(),
            _ => invocation.Expression.GetLocation(),
        };
    }
}
