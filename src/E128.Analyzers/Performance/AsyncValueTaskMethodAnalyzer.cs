using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Performance;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AsyncValueTaskMethodAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128411";

    private const string TaskOfTMetadataName = "System.Threading.Tasks.Task`1";
    private const string ValueTaskMetadataName = "System.Threading.Tasks.ValueTask";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Async method over a synchronously completed ValueTask",
        "Async method '{0}' awaits a ValueTask after synchronous work: check IsCompletedSuccessfully to skip the state machine",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "An async Task<T> method that awaits a ValueTask after synchronous work builds a state machine even when the " +
        "ValueTask completed synchronously. Check IsCompletedSuccessfully and return Task.FromResult on that path.");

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
            var taskOfTs = MetadataTypes.Find(start.Compilation, TaskOfTMetadataName);
            var valueTasks = MetadataTypes.Find(start.Compilation, ValueTaskMetadataName);
            if (taskOfTs.IsEmpty || valueTasks.IsEmpty)
            {
                return;
            }

            start.RegisterOperationBlockAction(
                blockContext => AnalyzeMethod(blockContext, taskOfTs, valueTasks));
        });
    }

    private static void AnalyzeMethod(
        OperationBlockAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> taskOfTs,
        ImmutableArray<INamedTypeSymbol> valueTasks)
    {
        if (context.OwningSymbol is not IMethodSymbol { MethodKind: MethodKind.Ordinary, IsAsync: true } method
            || !MetadataTypes.ContainsOriginalDefinition(taskOfTs, method.ReturnType))
        {
            return;
        }

        var census = new AwaitCensus();
        var bodies = new List<IBlockOperation>();
        foreach (var root in context.OperationBlocks)
        {
            census.Visit(root);
            AddBody(root, bodies);
        }

        if (census.Count is not 1 || census.Await is not { } awaitOperation)
        {
            return;
        }

        if (!IsEligibleAwait(awaitOperation, bodies, valueTasks))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, awaitOperation.Syntax.GetLocation(), method.Name));
    }

    private static bool IsEligibleAwait(
        IAwaitOperation awaitOperation,
        List<IBlockOperation> bodies,
        ImmutableArray<INamedTypeSymbol> valueTasks)
    {
        if (awaitOperation.Parent is not IExpressionStatementOperation statement
            || statement.Parent is not IBlockOperation block
            || !bodies.Contains(block)
            || HasNoPrecedingStatement(block, statement))
        {
            return false;
        }

        return IsValueTask(AwaitedExpression(awaitOperation.Operation), valueTasks);
    }

    private static bool HasNoPrecedingStatement(IBlockOperation block, IOperation statement)
    {
        var seenStatement = false;
        foreach (var operation in block.Operations)
        {
            if (ReferenceEquals(operation, statement))
            {
                return !seenStatement;
            }

            seenStatement = true;
        }

        return true;
    }

    private static IOperation AwaitedExpression(IOperation operand)
    {
        return operand is IInvocationOperation { TargetMethod: { } target, Instance: { } instance }
            && string.Equals(target.Name, "ConfigureAwait", StringComparison.Ordinal)
                ? instance
                : operand;
    }

    private static bool IsValueTask(IOperation operation, ImmutableArray<INamedTypeSymbol> valueTasks)
    {
        return MetadataTypes.ContainsOriginalDefinition(valueTasks, operation.Type);
    }

    private static void AddBody(IOperation root, List<IBlockOperation> bodies)
    {
        var body = root is IMethodBodyOperation methodBody ? methodBody.BlockBody : root;
        if (body is not IBlockOperation block)
        {
            return;
        }

        bodies.Add(block);
    }

    private sealed class AwaitCensus
    {
        internal int Count { get; private set; }

        internal IAwaitOperation? Await { get; private set; }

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
