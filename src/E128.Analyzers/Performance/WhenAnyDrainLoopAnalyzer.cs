using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128469: Reports a <c lang="csharp">while</c> loop that drains a task collection with
///     <c lang="csharp">Task.WhenAny</c> and removes the finished task from the same collection.
///     Each pass registers a continuation on every pending task, so the drain costs O(n squared).
///     <c lang="csharp">Task.WhenEach</c> yields each task once as it completes.
/// </summary>
/// <remarks>
///     The rule needs <c lang="csharp">Task.WhenEach</c> in the compilation, a nonempty count test,
///     and a <c lang="csharp">Remove</c> call on the collection. It skips direct refill calls and nested
///     lambdas. Info severity and no code fix: the rewrite must keep fault handling and
///     observation order, and <c lang="csharp">WhenEach</c> does not throw for a faulted task.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class WhenAnyDrainLoopAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128469";

    private const string TaskMetadataName = "System.Threading.Tasks.Task";

    private static readonly ImmutableHashSet<string> RefillMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal, "Add", "AddRange", "Insert", "InsertRange", "Enqueue", "Push");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Task.WhenAny drain loop can use Task.WhenEach",
        "This loop drains '{0}' with 'Task.WhenAny' and 'Remove': 'Task.WhenEach' yields each task once without re-registering on every pending task",
        "E128-Performance",
        DiagnosticSeverity.Info,
        true,
        "A WhenAny drain loop registers a continuation on every pending task on each pass, so the cost grows with " +
        "the square of the task count. Task.WhenEach yields each task as it completes. Keep the existing fault " +
        "handling: the enumeration does not throw when a task faults.");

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
            var taskTypes = MetadataTypes.Find(start.Compilation, TaskMetadataName);
            if (taskTypes.IsEmpty || !MetadataTypes.HasMethod(start.Compilation, TaskMetadataName, "WhenEach"))
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => Analyze(nodeContext, taskTypes),
                SyntaxKind.WhileStatement);
        });
    }

    private static void Analyze(SyntaxNodeAnalysisContext context, ImmutableArray<INamedTypeSymbol> taskTypes)
    {
        var loop = (WhileStatementSyntax)context.Node;
        var calls = SyntaxBoundary.DescendantsOutsideNestedFunctions(loop.Statement, includeSelf: true)
            .OfType<InvocationExpressionSyntax>()
            .ToList();

        foreach (var whenAny in calls)
        {
            if (DrainedCollection(context, whenAny, taskTypes) is { } collection
                && HasNonemptyCondition(context, loop.Condition, collection)
                && RemovesWithoutRefill(context, calls, collection))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, whenAny.GetLocation(), collection.Name));
            }
        }
    }

    private static bool RemovesWithoutRefill(
        SyntaxNodeAnalysisContext context,
        List<InvocationExpressionSyntax> calls,
        ISymbol collection)
    {
        return calls.Exists(call => CallsOnCollection(context, call, collection, "Remove"))
               && !calls.Exists(call => AddsToCollection(context, call, collection));
    }

    private static ISymbol? DrainedCollection(
        SyntaxNodeAnalysisContext context,
        InvocationExpressionSyntax whenAny,
        ImmutableArray<INamedTypeSymbol> taskTypes)
    {
        if (!string.Equals(InvocationNames.GetName(whenAny), "WhenAny", StringComparison.Ordinal)
            || whenAny.ArgumentList.Arguments.Count is not 1
            || context.SemanticModel.GetSymbolInfo(whenAny, context.CancellationToken).Symbol is not IMethodSymbol method
            || !MetadataTypes.Contains(taskTypes, method.ContainingType))
        {
            return null;
        }

        var collection = context.SemanticModel
            .GetSymbolInfo(whenAny.ArgumentList.Arguments[0].Expression, context.CancellationToken)
            .Symbol;
        return collection is ILocalSymbol or IParameterSymbol or IFieldSymbol or IPropertySymbol ? collection : null;
    }

    private static bool HasNonemptyCondition(SyntaxNodeAnalysisContext context, ExpressionSyntax condition, ISymbol collection)
    {
        return ExpressionUnwrapper.Parentheses(condition) is BinaryExpressionSyntax comparison
               && comparison.Kind() is SyntaxKind.GreaterThanExpression or SyntaxKind.NotEqualsExpression
               && ExpressionUnwrapper.Parentheses(comparison.Left) is MemberAccessExpressionSyntax count
               && string.Equals(count.Name.Identifier.ValueText, "Count", StringComparison.Ordinal)
               && context.SemanticModel.GetConstantValue(comparison.Right, context.CancellationToken) is { HasValue: true, Value: 0 }
               && IsCollection(context, count.Expression, collection);
    }

    private static bool AddsToCollection(SyntaxNodeAnalysisContext context, InvocationExpressionSyntax call, ISymbol collection)
    {
        return call.Expression is MemberAccessExpressionSyntax access
               && RefillMethods.Contains(access.Name.Identifier.ValueText)
               && IsCollection(context, access.Expression, collection);
    }

    private static bool CallsOnCollection(SyntaxNodeAnalysisContext context, InvocationExpressionSyntax call, ISymbol collection, string name)
    {
        return call.Expression is MemberAccessExpressionSyntax access
               && string.Equals(access.Name.Identifier.ValueText, name, StringComparison.Ordinal)
               && IsCollection(context, access.Expression, collection);
    }

    private static bool IsCollection(SyntaxNodeAnalysisContext context, ExpressionSyntax receiver, ISymbol collection)
    {
        return SymbolEqualityComparer.Default.Equals(
            context.SemanticModel.GetSymbolInfo(receiver, context.CancellationToken).Symbol,
            collection);
    }
}
