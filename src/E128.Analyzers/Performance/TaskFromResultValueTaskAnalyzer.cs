using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128460: Reports a non-async <c lang="csharp">Task</c> or <c lang="csharp">Task&lt;T&gt;</c>
///     method with a <c lang="csharp">return Task.FromResult(...)</c> path when the project opts in
///     with <c lang="csharp">e128_prefer_valuetask_return = true</c>. A completed path allocates a
///     Task object today; a ValueTask return removes that allocation but changes the API contract.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TaskFromResultValueTaskAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128460";

    internal const string OptionKey = "e128_prefer_valuetask_return";

    private const string TaskMetadataName = "System.Threading.Tasks.Task";
    private const string TaskOfTMetadataName = "System.Threading.Tasks.Task`1";
    private const string ValueTaskMetadataName = "System.Threading.Tasks.ValueTask";
    private const string ValueTaskOfTMetadataName = "System.Threading.Tasks.ValueTask`1";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Non-async Task method returns Task.FromResult",
        "Method '{0}' returns Task.FromResult; return ValueTask to avoid the task allocation when the path completes synchronously",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "Enabled by e128_prefer_valuetask_return = true. A non-async method that returns Task or Task<T> "
        + "and completes a path with Task.FromResult allocates a Task on each completed call. "
        + "A ValueTask return avoids that allocation, but it changes the API contract, so the rule stays report-only.");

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
            if (!IsEnabled(start.Options.AnalyzerConfigOptionsProvider))
            {
                return;
            }

            var taskTypes = MetadataTypes.Find(start.Compilation, TaskMetadataName);
            var taskOfTTypes = MetadataTypes.Find(start.Compilation, TaskOfTMetadataName);
            var valueTaskTypes = MetadataTypes.Find(start.Compilation, ValueTaskMetadataName);
            var valueTaskOfTTypes = MetadataTypes.Find(start.Compilation, ValueTaskOfTMetadataName);
            if (taskTypes.IsEmpty
                || taskOfTTypes.IsEmpty
                || valueTaskTypes.IsEmpty
                || valueTaskOfTTypes.IsEmpty)
            {
                return;
            }

            start.RegisterOperationBlockAction(
                block => AnalyzeMethod(block, taskTypes, taskOfTTypes));
        });
    }

    private static bool IsEnabled(AnalyzerConfigOptionsProvider provider)
    {
        return provider.GlobalOptions.TryGetValue(OptionKey, out var value)
               && string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
    }

    private static void AnalyzeMethod(
        OperationBlockAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> taskTypes,
        ImmutableArray<INamedTypeSymbol> taskOfTTypes)
    {
        if (context.OwningSymbol is not IMethodSymbol
            {
                MethodKind: MethodKind.Ordinary,
                IsAsync: false,
                IsIterator: false,
                IsOverride: false,
                IsVirtual: false
            } method
            || !IsTaskReturn(method.ReturnType, taskTypes, taskOfTTypes)
            || !HasTaskFromResultReturn(context.OperationBlocks, taskTypes, context.CancellationToken)
            || InterfaceMembers.Implements(method)
            || method.DeclaringSyntaxReferences.Length is 0
            || method.DeclaringSyntaxReferences[0].GetSyntax(context.CancellationToken) is not MethodDeclarationSyntax declaration)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            declaration.Identifier.GetLocation(),
            method.Name));
    }

    private static bool IsTaskReturn(
        ITypeSymbol returnType,
        ImmutableArray<INamedTypeSymbol> taskTypes,
        ImmutableArray<INamedTypeSymbol> taskOfTTypes)
    {
        return MetadataTypes.Contains(taskTypes, returnType)
               || MetadataTypes.ContainsOriginalDefinition(taskOfTTypes, returnType);
    }

    private static bool HasTaskFromResultReturn(
        ImmutableArray<IOperation> operations,
        ImmutableArray<INamedTypeSymbol> taskTypes,
        CancellationToken cancellationToken)
    {
        foreach (var root in operations)
        {
            if (ContainsTaskFromResultReturn(root, taskTypes, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsTaskFromResultReturn(
        IOperation root,
        ImmutableArray<INamedTypeSymbol> taskTypes,
        CancellationToken cancellationToken)
    {
        var pending = new Stack<IOperation>();
        pending.Push(root);

        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var operation = pending.Pop();
            if (operation is IAnonymousFunctionOperation or ILocalFunctionOperation)
            {
                continue;
            }

            if (operation is IReturnOperation { ReturnedValue: { } returned }
                && OperationUnwrapper.Conversions(returned) is IInvocationOperation invocation
                && invocation.TargetMethod is { } target
                && string.Equals(target.Name, "FromResult", StringComparison.Ordinal)
                && MetadataTypes.Contains(taskTypes, target.ContainingType))
            {
                return true;
            }

            foreach (var child in operation.ChildOperations)
            {
                pending.Push(child);
            }
        }

        return false;
    }
}
