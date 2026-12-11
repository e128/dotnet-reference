using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128362: Reports an <c lang="csharp">async</c> method that only passes one task through.
///     The method awaits that task as the operand of a <c lang="csharp">return</c>, as an
///     expression body, or as its last statement, and it has no other await. The method can
///     return the task and drop the compiler-generated state machine.
/// </summary>
/// <remarks>
///     <para>
///         The method must have exactly one await. An <c lang="csharp">await foreach</c> and an
///         <c lang="csharp">await using</c> count as awaits. The await must sit in a statement
///         that is a direct child of the method body, and that statement must be the only
///         operation of the body. A statement before it can throw before the task is returned,
///         so returning the task would change where that exception surfaces. A statement
///         after it would run before the awaited task completes. A
///         <c lang="csharp">try</c>, <c lang="csharp">catch</c>, <c lang="csharp">finally</c>,
///         <c lang="csharp">lock</c>, loop, or <c lang="csharp">using</c> statement therefore
///         never encloses the awaited statement. Any other <c lang="csharp">return</c> keeps the
///         rule silent, because removing <c lang="csharp">async</c> would force that return to
///         build a task.
///     </para>
///     <para>
///         The awaited task must have exactly the type of the method return type. A
///         <c lang="csharp">ConfigureAwait</c> call on that task does not change the answer,
///         because no code runs after the await. The method must return
///         <c lang="csharp">Task</c>, <c lang="csharp">Task&lt;TResult&gt;</c>,
///         <c lang="csharp">ValueTask</c>, or <c lang="csharp">ValueTask&lt;TResult&gt;</c>.
///     </para>
///     <para>
///         The rule skips generated code and offers no code fix, because returning the task
///         changes where an exception from the call surfaces. A lambda, an anonymous method,
///         and a local function are never reported, and an await inside one does not count
///         toward the containing method.
///     </para>
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnnecessaryAsyncAwaitAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128362";

    private const string TaskMetadataName = "System.Threading.Tasks.Task";

    private const string TaskOfTMetadataName = "System.Threading.Tasks.Task`1";

    private const string ValueTaskMetadataName = "System.Threading.Tasks.ValueTask";

    private const string ValueTaskOfTMetadataName = "System.Threading.Tasks.ValueTask`1";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Unnecessary async and await",
        "Return the task directly instead of awaiting it in this async method",
        "E128-Performance",
        DiagnosticSeverity.Info,
        true,
        "An async method that only awaits one task and returns its result adds a state machine for no benefit. Return the task directly.");

    /// <inheritdoc />

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <inheritdoc />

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
            var taskTypes = MetadataTypes.Find(start.Compilation, TaskMetadataName);
            var taskOfTTypes = MetadataTypes.Find(start.Compilation, TaskOfTMetadataName);
            if (taskTypes.IsEmpty || taskOfTTypes.IsEmpty)
            {
                return;
            }

            var passthroughTypes = taskTypes
                .AddRange(taskOfTTypes)
                .AddRange(MetadataTypes.Find(start.Compilation, ValueTaskMetadataName))
                .AddRange(MetadataTypes.Find(start.Compilation, ValueTaskOfTMetadataName));

            start.RegisterOperationBlockAction(
                blockContext => AnalyzeMethod(blockContext, passthroughTypes));
        });
    }

    private static void AnalyzeMethod(
        OperationBlockAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> types)
    {
        if (context.OwningSymbol is not IMethodSymbol { MethodKind: MethodKind.Ordinary, IsAsync: true } method
            || !IsPassthroughTaskType(method.ReturnType, types))
        {
            return;
        }

        var census = new AwaitCensus();
        var bodies = new List<IOperation>();
        foreach (var root in context.OperationBlocks)
        {
            census.Visit(root);
            AddBody(root, bodies);
        }

        if (census.Count is not 1 || census.Await is not { } awaitOperation)
        {
            return;
        }

        var statement = PassthroughStatement(awaitOperation, method, types);
        var otherReturns = census.Returns - (statement is IReturnOperation ? 1 : 0);
        if (statement is null || otherReturns is not 0 || !IsSoleBlockOperation(statement, bodies))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, awaitOperation.Syntax.GetLocation()));
    }

    private static IOperation? PassthroughStatement(
        IAwaitOperation awaitOperation,
        IMethodSymbol method,
        ImmutableArray<INamedTypeSymbol> types)
    {
        var awaited = AwaitedTask(awaitOperation.Operation);
        if (!SymbolEqualityComparer.Default.Equals(awaited.Type, method.ReturnType)
            || !IsPassthroughTaskType(awaited.Type, types))
        {
            return null;
        }

        var parent = awaitOperation.Parent;
        while (parent is IConversionOperation { Conversion.IsIdentity: true })
        {
            parent = parent.Parent;
        }

        return parent is IReturnOperation or IExpressionStatementOperation ? parent : null;
    }

    private static IOperation AwaitedTask(IOperation operand)
    {
        return operand is IInvocationOperation { TargetMethod: { } target, Instance: { } instance }
            && string.Equals(target.Name, "ConfigureAwait", StringComparison.Ordinal)
                ? instance
                : operand;
    }

    private static void AddBody(IOperation root, List<IOperation> bodies)
    {
        var body = root is IMethodBodyOperation methodBody
            ? methodBody.BlockBody ?? methodBody.ExpressionBody
            : root;

        if (body is not IBlockOperation block)
        {
            return;
        }

        bodies.Add(block);
    }

    private static bool IsSoleBlockOperation(IOperation statement, List<IOperation> bodies)
    {
        return statement.Parent is IBlockOperation block
               && bodies.Exists(body => ReferenceEquals(body, block))
               && block.Operations.Length is 1
               && ReferenceEquals(block.Operations[0], statement);
    }

    private static bool IsPassthroughTaskType(
        ITypeSymbol? type,
        ImmutableArray<INamedTypeSymbol> types)
    {
        return type is INamedTypeSymbol named
               && MetadataTypes.ContainsOriginalDefinition(types, named);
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
