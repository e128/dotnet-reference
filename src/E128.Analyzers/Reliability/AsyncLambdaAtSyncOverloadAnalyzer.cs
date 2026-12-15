using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Reports an async lambda passed to a delegate parameter that returns void or Task when the
///     callee's type also declares a matching <c lang="csharp">NameAsync</c> method that takes a Task-returning delegate.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AsyncLambdaAtSyncOverloadAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128369";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Async lambda passed to a synchronous overload",
        "An async lambda passed to '{0}' returns at the first await, so the caller cannot observe completion, retries, or failures",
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
        context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.InvocationExpression);
    }

    /// <summary>
    ///     Finds the <c lang="csharp">NameAsync</c> sibling of <paramref name="method" /> that accepts a Task-returning
    ///     delegate where <paramref name="lambdaParameter" /> takes a void or Task delegate. The sibling
    ///     has the same parameter count, the same types at every other position, and is accessible at
    ///     <paramref name="position" />. Returns null when no sibling qualifies.
    /// </summary>
    internal static IMethodSymbol? FindAsyncSibling(
        SemanticModel semanticModel,
        int position,
        IMethodSymbol method,
        IParameterSymbol lambdaParameter)
    {
        var sync = (method.ReducedFrom ?? method).OriginalDefinition;
        var ordinal = IndexOfParameter(sync, lambdaParameter.Name);
        if (ordinal < 0 || sync.ContainingType is null)
        {
            return null;
        }

        var asyncName = sync.Name + "Async";
        for (var type = sync.ContainingType; type is not null; type = type.BaseType)
        {
            foreach (var member in type.GetMembers(asyncName))
            {
                if (member is IMethodSymbol candidate
                    && IsMatchingSibling(candidate, sync, ordinal)
                    && semanticModel.IsAccessible(position, candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (!HasAsyncLambdaArgument(invocation))
        {
            return;
        }

        if (context.SemanticModel.GetOperation(invocation, context.CancellationToken) is not IInvocationOperation operation)
        {
            return;
        }

        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            if (!IsAsyncFunction(argument.Expression)
                || FindParameter(operation, argument) is not { } parameter
                || !IsVoidOrTaskDelegate(parameter.Type)
                || FindAsyncSibling(context.SemanticModel, invocation.SpanStart, operation.TargetMethod, parameter) is null)
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation(), operation.TargetMethod.Name));
            return;
        }
    }

    private static bool HasAsyncLambdaArgument(InvocationExpressionSyntax invocation)
    {
        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            if (IsAsyncFunction(argument.Expression))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAsyncFunction(ExpressionSyntax expression)
    {
        return expression is AnonymousFunctionExpressionSyntax function
               && !function.AsyncKeyword.IsKind(SyntaxKind.None);
    }

    private static IParameterSymbol? FindParameter(IInvocationOperation operation, ArgumentSyntax argument)
    {
        foreach (var argumentOperation in operation.Arguments)
        {
            if (argumentOperation.Syntax == argument || argumentOperation.Value.Syntax == argument.Expression)
            {
                return argumentOperation.Parameter;
            }
        }

        return null;
    }

    private static bool IsVoidOrTaskDelegate(ITypeSymbol type)
    {
        return type is INamedTypeSymbol { DelegateInvokeMethod: { } invoke }
               && (invoke.ReturnsVoid || IsPlainTask(invoke.ReturnType));
    }

    private static bool IsPlainTask(ITypeSymbol type)
    {
        return type is INamedTypeSymbol { Arity: 0 } && TypeSymbols.IsNamed(type, "Task", "System.Threading.Tasks");
    }

    private static bool IsTaskOrTaskOfT(ITypeSymbol type)
    {
        return TypeSymbols.IsNamed(type, "Task", "System.Threading.Tasks");
    }

    private static int IndexOfParameter(IMethodSymbol method, string name)
    {
        for (var index = 0; index < method.Parameters.Length; index++)
        {
            if (string.Equals(method.Parameters[index].Name, name, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private static bool IsMatchingSibling(IMethodSymbol candidate, IMethodSymbol sync, int ordinal)
    {
        if (candidate.IsStatic != sync.IsStatic || candidate.Parameters.Length != sync.Parameters.Length)
        {
            return false;
        }

        if (candidate.Parameters[ordinal].Type is not INamedTypeSymbol { DelegateInvokeMethod: { } asyncInvoke }
            || !IsTaskOrTaskOfT(asyncInvoke.ReturnType)
            || sync.Parameters[ordinal].Type is not INamedTypeSymbol { DelegateInvokeMethod: { } syncInvoke }
            || !HasSameParameterTypes(syncInvoke, asyncInvoke))
        {
            return false;
        }

        for (var index = 0; index < sync.Parameters.Length; index++)
        {
            if (index != ordinal
                && !SymbolEqualityComparer.Default.Equals(sync.Parameters[index].Type, candidate.Parameters[index].Type))
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasSameParameterTypes(IMethodSymbol syncInvoke, IMethodSymbol asyncInvoke)
    {
        if (asyncInvoke.Parameters.Length != syncInvoke.Parameters.Length)
        {
            return false;
        }

        for (var index = 0; index < syncInvoke.Parameters.Length; index++)
        {
            if (!SymbolEqualityComparer.Default.Equals(syncInvoke.Parameters[index].Type, asyncInvoke.Parameters[index].Type))
            {
                return false;
            }
        }

        return true;
    }
}
