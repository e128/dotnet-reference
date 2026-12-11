using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128350: Reports a call that returns <c lang="csharp">Task</c> or
///     <c lang="csharp">Task&lt;TResult&gt;</c> and whose result is discarded in a synchronous function.
/// </summary>
/// <remarks>
///     A task reports its completion and its exception through the returned object. A caller that
///     drops the object never sees either. The compiler reports this shape inside an
///     <c lang="csharp">async</c> method as CS4014, and this rule reads the shape the compiler leaves
///     alone: an invocation that is the whole of an expression statement in a method, local function
///     or lambda that is not <c lang="csharp">async</c>. A <c lang="csharp">ValueTask</c>, an
///     invocation inside an expression tree, and a result that is assigned, returned, awaited,
///     passed as an argument or discarded with <c lang="csharp">_ =</c> stay silent. The rule skips
///     generated code and offers no code fix, because the caller chooses whether to await the call,
///     observe it later or route the failure to a handler.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnobservedTaskResultAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128350";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Unobserved task result",
        "Observe the task returned by this call or await it",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A synchronous method drops the task that a call returns, so the call's completion and its " +
        "exception are never observed. Await the call, return the task, or route the failure to a handler.");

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
            var taskTypes = MetadataTypes.Find(start.Compilation, "System.Threading.Tasks.Task");
            var genericTaskTypes = MetadataTypes.Find(start.Compilation, "System.Threading.Tasks.Task`1");

            if (taskTypes.IsEmpty && genericTaskTypes.IsEmpty)
            {
                return;
            }

            start.RegisterOperationAction(
                operationContext => Analyze(operationContext, taskTypes, genericTaskTypes),
                OperationKind.Invocation);
        });
    }

    private static void Analyze(
        OperationAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> taskTypes,
        ImmutableArray<INamedTypeSymbol> genericTaskTypes)
    {
        var invocation = (IInvocationOperation)context.Operation;

        if (!IsObservedTaskType(invocation.Type, taskTypes, genericTaskTypes)
            || invocation.Parent is not IExpressionStatementOperation
            || IsInAsyncFunction(invocation, context.ContainingSymbol)
            || IsInsideExpressionTree(invocation))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.Syntax.GetLocation()));
    }

    private static bool IsObservedTaskType(
        ITypeSymbol? type,
        ImmutableArray<INamedTypeSymbol> taskTypes,
        ImmutableArray<INamedTypeSymbol> genericTaskTypes)
    {
        return MetadataTypes.ContainsOriginalDefinition(taskTypes, type)
               || MetadataTypes.ContainsOriginalDefinition(genericTaskTypes, type);
    }

    /// <summary>
    ///     The compiler reports CS4014 inside the nearest async function only, so this rule reads the
    ///     nearest function rather than the containing member. A synchronous lambda inside an async
    ///     method still reports, and an async lambda inside a synchronous method stays silent.
    /// </summary>
    private static bool IsInAsyncFunction(IOperation operation, ISymbol containingSymbol)
    {
        for (var parent = operation.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is IAnonymousFunctionOperation lambda)
            {
                return lambda.Symbol.IsAsync;
            }

            if (parent is ILocalFunctionOperation localFunction)
            {
                return localFunction.Symbol.IsAsync;
            }

            if (parent is IMethodBodyOperation)
            {
                return IsAsyncMethod(containingSymbol);
            }
        }

        return IsAsyncMethod(containingSymbol);
    }

    private static bool IsAsyncMethod(ISymbol symbol)
    {
        return symbol is IMethodSymbol { IsAsync: true };
    }

    /// <summary>
    ///     An expression tree records the call and never runs it, so the discarded task is not a
    ///     runtime defect.
    /// </summary>
    private static bool IsInsideExpressionTree(IOperation operation)
    {
        for (var parent = operation.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is ILocalFunctionOperation or IMethodBodyOperation)
            {
                return false;
            }

            if (parent is IAnonymousFunctionOperation lambda && IsExpressionLambda(lambda))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsExpressionLambda(IAnonymousFunctionOperation lambda)
    {
        var outer = lambda.Parent;
        while (outer is IParenthesizedOperation or IDelegateCreationOperation)
        {
            outer = outer.Parent;
        }

        return outer switch
        {
            IConversionOperation { Type: INamedTypeSymbol conversionType } =>
                IsExpressionType(conversionType),
            IArgumentOperation { Parameter.Type: INamedTypeSymbol parameterType } =>
                IsExpressionType(parameterType),
            _ => false,
        };
    }

    private static bool IsExpressionType(INamedTypeSymbol type)
    {
        return TypeSymbols.IsNamed(type, "Expression", "System.Linq.Expressions")
               || TypeSymbols.IsNamed(type, "LambdaExpression", "System.Linq.Expressions");
    }
}
