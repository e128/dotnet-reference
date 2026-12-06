using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128279: Flags TaskFactory.StartNew whose delegate returns an awaitable, when the outer task
///     is awaited once or converted to Task. The inner task then runs unobserved.
///     Ported from AsyncFixer AsyncFixer05.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NestedTaskFromStartNewAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128279";

    private const string StartNewMethodName = "StartNew";

    private const string TaskFactoryTypeName = "TaskFactory";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Nested task from TaskFactory.StartNew is not unwrapped",
        "TaskFactory.StartNew wraps the returned task in an outer task. Await the inner task with Unwrap, or use Task.Run.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "StartNew returns a task whose result is the task that the delegate returned. Awaiting the outer task " +
        "completes before the inner task, so the work is not awaited and its exception is not observed.");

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
        if (!IsNestedStartNew(invocation, context))
        {
            return;
        }

        if (!IsAwaitedOnce(invocation) && !IsConvertedToNonGenericTask(invocation, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    private static bool IsNestedStartNew(
        InvocationExpressionSyntax invocation,
        SyntaxNodeAnalysisContext context)
    {
        var symbol = context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol;
        return symbol is IMethodSymbol method
               && IsTaskFactoryStartNew(method)
               && ReturnsNestedTask(method);
    }

    private static bool IsTaskFactoryStartNew(IMethodSymbol method)
    {
        return string.Equals(method.Name, StartNewMethodName, StringComparison.Ordinal)
               && method.ContainingType is { } containing
               && string.Equals(containing.Name, TaskFactoryTypeName, StringComparison.Ordinal)
               && Namespaces.Equals(containing.ContainingNamespace, "System.Threading.Tasks");
    }

    private static bool ReturnsNestedTask(IMethodSymbol method)
    {
        return method.ReturnType is INamedTypeSymbol outer
               && TaskTypes.IsGenericTask(outer)
               && outer.TypeArguments[0] is INamedTypeSymbol inner
               && TaskTypes.IsTaskOrValueTask(inner);
    }

    private static bool IsAwaitedOnce(InvocationExpressionSyntax invocation)
    {
        if (EnclosingAwait(invocation) is not { } awaited)
        {
            return false;
        }

        SyntaxNode awaitNode = awaited;
        while (awaitNode.Parent is ParenthesizedExpressionSyntax parenthesized)
        {
            awaitNode = parenthesized;
        }

        return awaitNode.Parent is not AwaitExpressionSyntax;
    }

    private static bool IsConvertedToNonGenericTask(
        InvocationExpressionSyntax invocation,
        SyntaxNodeAnalysisContext context)
    {
        if (EnclosingAwait(invocation) is not null)
        {
            return false;
        }

        var converted = context.SemanticModel
            .GetTypeInfo(invocation, context.CancellationToken)
            .ConvertedType;
        return TaskTypes.IsNonGenericTask(converted);
    }

    private static AwaitExpressionSyntax? EnclosingAwait(InvocationExpressionSyntax invocation)
    {
        SyntaxNode current = invocation;
        while (current.Parent is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized;
        }

        return current.Parent as AwaitExpressionSyntax;
    }
}
