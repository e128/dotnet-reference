using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PlaceholderAwaitAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128385";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Remove a placeholder await",
        "Remove the placeholder await and the async modifier, or await real asynchronous work",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "An await of Task.CompletedTask, Task.FromResult or Task.Delay(0) completes at once, so the async method adds a state machine and no asynchrony. Return a completed task from a method without the async modifier, or await real asynchronous work. Removing async moves where a synchronous throw surfaces.");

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
            if (!SyntaxTokenScan.ContainsAny(
                    start.Compilation,
                    ["CompletedTask", "FromResult", "Delay"],
                    start.CancellationToken))
            {
                return;
            }

            var symbols = TaskSymbols.Create(start.Compilation);
            if (symbols is null)
            {
                return;
            }

            var timeSpan = FrameworkTypes.ResolveUnique(start.Compilation, "System.TimeSpan");
            start.RegisterOperationAction(
                operationContext => AnalyzeAwait(operationContext, symbols, timeSpan),
                OperationKind.Await);
        });
    }

    private static void AnalyzeAwait(OperationAnalysisContext context, TaskSymbols symbols, INamedTypeSymbol? timeSpan)
    {
        var awaitOperation = (IAwaitOperation)context.Operation;
        if (!IsPlaceholder(awaitOperation.Operation, symbols, timeSpan))
        {
            return;
        }

        var root = FindFunctionRoot(awaitOperation);
        if (IsIteratorFunction(root, context.ContainingSymbol) || IsOwnedByPassThroughRule(awaitOperation, root, symbols, context.ContainingSymbol))
        {
            return;
        }

        var first = true;
        var real = false;
        Scan(root, awaitOperation, ref first, ref real, symbols, timeSpan);
        if (!first || real)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, awaitOperation.Syntax.GetLocation()));
    }

    private static bool IsOwnedByPassThroughRule(
        IAwaitOperation awaitOperation,
        IOperation root,
        TaskSymbols symbols,
        ISymbol containingSymbol)
    {
        if (containingSymbol is not IMethodSymbol { MethodKind: MethodKind.Ordinary, IsAsync: true } method
            || !symbols.IsPassthroughTaskType(method.ReturnType))
        {
            return false;
        }

        var census = new AwaitCensus();
        census.Visit(root);
        if (census.Count is not 1 || !ReferenceEquals(census.Await, awaitOperation))
        {
            return false;
        }

        var parent = ParentStatement(awaitOperation);
        return parent is not null
            && IsPassthroughReturn(awaitOperation, method, census, parent)
            && IsSoleStatement(parent, root);
    }

    private static bool IsSoleStatement(IOperation parent, IOperation root)
    {
        var body = root is IMethodBodyOperation methodBody
            ? methodBody.BlockBody ?? methodBody.ExpressionBody
            : root;
        return parent.Parent is IBlockOperation block
            && ReferenceEquals(block, body)
            && block.Operations.Length is 1
            && ReferenceEquals(block.Operations[0], parent);
    }

    private static IOperation? ParentStatement(IAwaitOperation awaitOperation)
    {
        var parent = awaitOperation.Parent;
        while (parent is IConversionOperation { Conversion.IsIdentity: true })
        {
            parent = parent.Parent;
        }

        return parent is IReturnOperation or IExpressionStatementOperation ? parent : null;
    }

    private static bool IsPassthroughReturn(
        IAwaitOperation awaitOperation,
        IMethodSymbol method,
        AwaitCensus census,
        IOperation parent)
    {
        var awaited = AwaitedTask(awaitOperation.Operation);
        if (!SymbolEqualityComparer.Default.Equals(awaited.Type, method.ReturnType))
        {
            return false;
        }

        var otherReturns = census.Returns - (parent is IReturnOperation ? 1 : 0);
        return otherReturns is 0;
    }

    private static IOperation AwaitedTask(IOperation operand)
    {
        return operand is IInvocationOperation { TargetMethod: { } target, Instance: { } instance }
               && string.Equals(target.Name, "ConfigureAwait", StringComparison.Ordinal)
            ? instance
            : operand;
    }

    private static void Scan(IOperation operation, IAwaitOperation target, ref bool first, ref bool real, TaskSymbols symbols, INamedTypeSymbol? timeSpan)
    {
        foreach (var child in operation.ChildOperations)
        {
            if (child is IAnonymousFunctionOperation or ILocalFunctionOperation)
            {
                continue;
            }

            if (child is IAwaitOperation other)
            {
                if (!ReferenceEquals(other, target) && other.Syntax.SpanStart < target.Syntax.SpanStart)
                {
                    first = false;
                }

                real |= !IsPlaceholder(other.Operation, symbols, timeSpan);
            }
            else if (child is IForEachLoopOperation { IsAsynchronous: true }
                or IUsingOperation { IsAsynchronous: true }
                or IUsingDeclarationOperation { IsAsynchronous: true })
            {
                real = true;
            }

            Scan(child, target, ref first, ref real, symbols, timeSpan);
        }
    }

    private static IOperation FindFunctionRoot(IOperation operation)
    {
        var current = operation;
        while (current.Parent is { } parent)
        {
            if (parent is IAnonymousFunctionOperation or ILocalFunctionOperation)
            {
                return parent;
            }

            current = parent;
        }

        return current;
    }

    private static bool IsPlaceholder(IOperation operand, TaskSymbols symbols, INamedTypeSymbol? timeSpan)
    {
        var operation = Strip(operand);
        if (operation is IInvocationOperation { Instance: { } instance } configured
            && string.Equals(configured.TargetMethod.Name, "ConfigureAwait", StringComparison.Ordinal)
            && IsSafeConfigureAwait(configured))
        {
            operation = Strip(instance);
        }

        return operation switch
        {
            IPropertyReferenceOperation { Property: { } property } =>
                string.Equals(property.Name, "CompletedTask", StringComparison.Ordinal)
                && IsTaskOrValueTask(property.ContainingType, symbols),
            IInvocationOperation { TargetMethod: { } method } invocation when IsTaskOrValueTask(method.ContainingType, symbols) =>
                string.Equals(method.Name, "FromResult", StringComparison.Ordinal)
                || IsZeroDelayCall(method, invocation, symbols, timeSpan),
            _ => false,
        };
    }

    private static bool IsZeroDelayCall(
        IMethodSymbol method,
        IInvocationOperation invocation,
        TaskSymbols symbols,
        INamedTypeSymbol? timeSpan)
    {
        return string.Equals(method.Name, "Delay", StringComparison.Ordinal)
            && symbols.IsTask(method.ContainingType)
            && !invocation.Arguments.IsEmpty
            && IsZeroDelay(invocation.Arguments[0].Value, timeSpan)
            && HasNoCancellation(invocation);
    }

    private static bool IsIteratorFunction(IOperation root, ISymbol containingSymbol)
    {
        var symbol = root switch
        {
            IAnonymousFunctionOperation anonymous => anonymous.Symbol,
            ILocalFunctionOperation local => local.Symbol,
            _ => containingSymbol as IMethodSymbol,
        };

        return symbol?.IsIterator is true;
    }

    private static bool IsSafeConfigureAwait(IInvocationOperation invocation)
    {
        if (invocation.Arguments.Length is 0)
        {
            return true;
        }

        if (invocation.Arguments.Length is not 1)
        {
            return false;
        }

        var argument = invocation.Arguments[0];
        if (argument.Value.ConstantValue is not { HasValue: true } constant)
        {
            return false;
        }

        var type = argument.Parameter?.Type;
        if (type?.SpecialType is SpecialType.System_Boolean)
        {
            return constant.Value is bool;
        }

        return type is not null
            && string.Equals(type.Name, "ConfigureAwaitOptions", StringComparison.Ordinal)
            && Namespaces.Equals(type.ContainingNamespace, "System.Threading.Tasks")
            && constant.Value is 0;
    }

    private static bool HasNoCancellation(IInvocationOperation invocation)
    {
        foreach (var argument in invocation.Arguments)
        {
            if (string.Equals(argument.Parameter?.Name, "cancellationToken", StringComparison.Ordinal))
            {
                return IsNoneCancellation(argument.Value);
            }
        }

        return true;
    }

    private static bool IsNoneCancellation(IOperation value)
    {
        var operation = Strip(value);
        if (operation is IDefaultValueOperation)
        {
            return true;
        }

        return operation is IPropertyReferenceOperation { Property: { } property }
            && string.Equals(property.Name, "None", StringComparison.Ordinal)
            && property.IsStatic
            && string.Equals(property.Type.Name, "CancellationToken", StringComparison.Ordinal)
            && Namespaces.Equals(property.Type.ContainingNamespace, "System.Threading");
    }

    private static bool IsTaskOrValueTask(ITypeSymbol? type, TaskSymbols symbols)
    {
        return symbols.IsTask(type) || symbols.IsValueTask(type);
    }

    private static bool IsZeroDelay(IOperation value, INamedTypeSymbol? timeSpan)
    {
        var operation = Strip(value);
        if (IsZeroConstant(value) || IsZeroConstant(operation))
        {
            return true;
        }

        return operation is IFieldReferenceOperation { Field: { } field }
            && string.Equals(field.Name, "Zero", StringComparison.Ordinal)
            && timeSpan is not null
            && SymbolEqualityComparer.Default.Equals(field.ContainingType, timeSpan);
    }

    private static bool IsZeroConstant(IOperation operation)
    {
        if (operation.ConstantValue is not { HasValue: true, Value: { } value })
        {
            return false;
        }

        var code = Convert.GetTypeCode(value);
        return code is >= TypeCode.SByte and <= TypeCode.Decimal
               && Convert.ToDecimal(value, CultureInfo.InvariantCulture) is 0m;
    }

    private static IOperation Strip(IOperation operation)
    {
        var current = operation;
        while (true)
        {
            if (current is IConversionOperation conversion)
            {
                current = conversion.Operand;
            }
            else if (current is IParenthesizedOperation parenthesized)
            {
                current = parenthesized.Operand;
            }
            else
            {
                return current;
            }
        }
    }

    private sealed class AwaitCensus
    {
        internal int Count { get; private set; }

        internal IAwaitOperation? Await { get; private set; }

        internal int Returns { get; private set; }

        internal void Visit(IOperation root)
        {
            var pending = new Stack<IOperation>();
            pending.Push(root);

            while (pending.Count > 0)
            {
                var operation = pending.Pop();
                if (operation is IAnonymousFunctionOperation or ILocalFunctionOperation)
                {
                    continue;
                }

                if (operation is IReturnOperation)
                {
                    Returns++;
                }

                if (operation is IAwaitOperation awaitOperation)
                {
                    Count++;
                    Await = awaitOperation;
                }
                else if (operation is IForEachLoopOperation { IsAsynchronous: true }
                    or IUsingOperation { IsAsynchronous: true }
                    or IUsingDeclarationOperation { IsAsynchronous: true })
                {
                    Count++;
                }

                foreach (var child in operation.ChildOperations)
                {
                    pending.Push(child);
                }
            }
        }
    }
}
