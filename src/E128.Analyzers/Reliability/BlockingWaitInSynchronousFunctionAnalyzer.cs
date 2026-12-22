using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BlockingWaitInSynchronousFunctionAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128386";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Blocking wait in a synchronous function",
        "Await the task in an async function or call the async overload instead of blocking on it",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Task.Wait blocks the calling thread until the task completes, which can starve the thread pool or deadlock under a synchronization context. Make the function asynchronous, or pass an async callback to the Async overload, such as MustAsync beside Must.");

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
            if (!SyntaxTokenScan.ContainsAny(start.Compilation, ["Wait"], start.CancellationToken))
            {
                return;
            }

            var symbols = TaskSymbols.Create(start.Compilation);
            if (symbols is null)
            {
                return;
            }

            start.RegisterOperationAction(
                operationContext => Analyze(operationContext, symbols),
                OperationKind.Invocation);
        });
    }

    private static void Analyze(OperationAnalysisContext context, TaskSymbols symbols)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (!IsBlockingWait(invocation.TargetMethod, symbols))
        {
            return;
        }

        for (var parent = invocation.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is ILocalFunctionOperation)
            {
                return;
            }

            if (parent is IAnonymousFunctionOperation lambda)
            {
                if (IsConvertibleLambda(lambda, symbols))
                {
                    context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.Syntax.GetLocation()));
                }

                return;
            }
        }

        if (context.ContainingSymbol is not IMethodSymbol method || !IsConvertibleMethod(method, symbols))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.Syntax.GetLocation()));
    }

    private static bool IsBlockingWait(IMethodSymbol target, TaskSymbols symbols)
    {
        return string.Equals(target.Name, "Wait", StringComparison.Ordinal)
            && !target.IsStatic
            && symbols.IsTask(target.ContainingType);
    }

    private static bool IsConvertibleLambda(IAnonymousFunctionOperation lambda, TaskSymbols symbols)
    {
        if (lambda.Symbol.IsAsync || symbols.IsPassthroughTaskType(lambda.Symbol.ReturnType))
        {
            return false;
        }

        var outer = lambda.Parent;
        while (outer is IDelegateCreationOperation or IConversionOperation or IParenthesizedOperation)
        {
            outer = outer.Parent;
        }

        return outer is IArgumentOperation { Parent: IInvocationOperation call } argument
            && !IsExpressionTree(argument.Parameter?.Type)
            && !call.TargetMethod.Name.EndsWith("Async", StringComparison.Ordinal)
            && HasAsyncOverload(call.TargetMethod, symbols);
    }

    private static bool HasAsyncOverload(IMethodSymbol target, TaskSymbols symbols)
    {
        var asyncName = target.Name + "Async";
        for (var type = target.ContainingType; type is not null; type = type.BaseType)
        {
            foreach (var member in type.GetMembers(asyncName))
            {
                if (member is IMethodSymbol method && HasTaskDelegateParameter(method, symbols))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool HasTaskDelegateParameter(IMethodSymbol method, TaskSymbols symbols)
    {
        foreach (var parameter in method.Parameters)
        {
            if (parameter.Type is INamedTypeSymbol { TypeKind: TypeKind.Delegate } delegateType
                && delegateType.DelegateInvokeMethod is { } invoke
                && symbols.IsPassthroughTaskType(invoke.ReturnType))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsExpressionTree(ITypeSymbol? type)
    {
        var definition = type?.OriginalDefinition;
        return definition is not null
            && (string.Equals(definition.Name, "Expression", StringComparison.Ordinal)
                || string.Equals(definition.Name, "LambdaExpression", StringComparison.Ordinal))
            && Namespaces.Equals(definition.ContainingNamespace, "System.Linq.Expressions");
    }

    private static bool IsConvertibleMethod(IMethodSymbol method, TaskSymbols symbols)
    {
        return method.MethodKind is MethodKind.Ordinary
            && !method.IsAsync
            && !method.IsOverride
            && !method.IsImplicitlyDeclared
            && method.ExplicitInterfaceImplementations.Length is 0
            && !(method.IsStatic && string.Equals(method.Name, "Main", StringComparison.Ordinal))
            && !symbols.IsPassthroughTaskType(method.ReturnType)
            && !IsReachableOutsideAssembly(method)
            && !InterfaceMembers.Implements(method);
    }

    private static bool IsReachableOutsideAssembly(IMethodSymbol method)
    {
        return method.DeclaredAccessibility is Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal
            && ThreadingRuleSymbols.IsExternallyVisible(method.ContainingType);
    }
}
