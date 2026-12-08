using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128315: Flags a direct call of an AsyncEventHandler delegate, either through the delegate syntax
///     or through <c lang="csharp">Invoke</c>. C# does not await each handler in the invocation list, so
///     only the last handler's task comes back. Use the InvokeAsync extension method instead.
///     Parity with Microsoft.VisualStudio.Threading.Analyzers 18.12.1 VSTHRD106.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AsyncEventHandlerInvokedDirectlyAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128315";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Use InvokeAsync to raise async events",
        "The async event handler is invoked directly, so only one handler's task is observed. Use the InvokeAsync extension method and await its result.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "C# has no awareness of async event handlers. A direct call neither awaits every handler in the invocation " +
        "list nor runs them one after another. TplExtensions.InvokeAsync runs each handler to completion before it " +
        "starts the next one.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
                is not IMethodSymbol { MethodKind: MethodKind.DelegateInvoke } invoke
            || !TypeSymbols.IsNamed(
                invoke.ContainingType?.OriginalDefinition,
                "AsyncEventHandler",
                ThreadingRuleSymbols.ThreadingNamespace))
        {
            return;
        }

        if (IsInsideInvokeAsyncHelper(invocation, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    private static bool IsInsideInvokeAsyncHelper(InvocationExpressionSyntax invocation, SyntaxNodeAnalysisContext context)
    {
        return context.SemanticModel.GetEnclosingSymbol(invocation.SpanStart, context.CancellationToken)
                   is IMethodSymbol method
               && string.Equals(method.Name, "InvokeAsync", StringComparison.Ordinal)
               && TypeSymbols.IsNamed(method.ContainingType, "TplExtensions", ThreadingRuleSymbols.ThreadingNamespace);
    }
}
