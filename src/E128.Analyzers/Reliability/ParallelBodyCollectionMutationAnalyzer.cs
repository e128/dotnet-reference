using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128467: Reports a call that mutates a captured non-concurrent collection from the body of
///     <c lang="csharp">Parallel.For</c>, <c lang="csharp">ForEach</c>, <c lang="csharp">ForEachAsync</c>,
///     or <c lang="csharp">Invoke</c>. Several workers then write one <c lang="csharp">List</c>,
///     <c lang="csharp">Dictionary</c>, or similar collection at once, which corrupts it or throws.
/// </summary>
/// <remarks>
///     The rule reads a lambda or anonymous method argument and skips nested lambdas and local
///     functions. It stays silent on a collection that the body declares, on a lambda parameter such as
///     the thread-local state of <c lang="csharp">Parallel.For</c>, and on a call inside a
///     <c lang="csharp">lock</c> statement of the body. No code fix: the caller chooses a concurrent
///     collection, a lock, or per-worker results.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ParallelBodyCollectionMutationAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128467";

    private const string ParallelMetadataName = "System.Threading.Tasks.Parallel";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Parallel body mutates a non-concurrent collection",
        "'{0}' is a non-concurrent collection that this parallel body mutates: use a concurrent collection, a lock, or per-worker results",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "List, Dictionary, HashSet, Queue, Stack, and the other System.Collections.Generic collections " +
        "are not safe for concurrent writes. A parallel body that mutates a captured instance corrupts it or " +
        "throws. Use a concurrent collection, guard the call with a lock, or collect per-worker results.");

    private static readonly ImmutableHashSet<string> ParallelMethodNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "For",
        "ForEach",
        "ForEachAsync",
        "Invoke");

    private static readonly ImmutableHashSet<string> MutatingMethodNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Add",
        "AddRange",
        "AddFirst",
        "AddLast",
        "Clear",
        "Dequeue",
        "Enqueue",
        "Insert",
        "InsertRange",
        "Pop",
        "Push",
        "Remove",
        "RemoveAll",
        "RemoveAt",
        "RemoveFirst",
        "RemoveLast",
        "TryAdd");

    private static readonly ImmutableHashSet<string> CollectionTypeNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Dictionary",
        "HashSet",
        "LinkedList",
        "List",
        "Queue",
        "SortedDictionary",
        "SortedList",
        "SortedSet",
        "Stack");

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
            MetadataTypes.RegisterForType(
                start,
                ParallelMetadataName,
                AnalyzeInvocation,
                SyntaxKind.InvocationExpression));
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, INamedTypeSymbol parallelType)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (!ParallelMethodNames.Contains(InvocationNames.GetName(invocation) ?? string.Empty)
            || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
                is not IMethodSymbol { IsStatic: true } method
            || !SymbolEqualityComparer.Default.Equals(method.ContainingType, parallelType))
        {
            return;
        }

        AnalyzeBodies(context, invocation, string.Equals(method.Name, "Invoke", StringComparison.Ordinal));
    }

    private static void AnalyzeBodies(SyntaxNodeAnalysisContext context, InvocationExpressionSyntax invocation, bool isInvoke)
    {
        var mutations = new Dictionary<ISymbol, List<(AnonymousFunctionExpressionSyntax Body, InvocationExpressionSyntax Call)>>(SymbolEqualityComparer.Default);
        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            if (argument.Expression is not AnonymousFunctionExpressionSyntax { Body: { } body } lambda)
            {
                continue;
            }

            foreach (var call in SyntaxBoundary.DescendantsOutsideNestedFunctions(body, includeSelf: true).OfType<InvocationExpressionSyntax>())
            {
                if (SharedMutationReceiver(context, lambda, call) is not { } receiver)
                {
                    continue;
                }

                if (!isInvoke)
                {
                    Report(context, call);
                    continue;
                }

                if (!mutations.TryGetValue(receiver, out var sites))
                {
                    sites = [];
                    mutations.Add(receiver, sites);
                }

                sites.Add((lambda, call));
            }
        }

        ReportSharedInvokeMutations(context, mutations.Values);
    }

    private static void ReportSharedInvokeMutations(
        SyntaxNodeAnalysisContext context,
        IEnumerable<List<(AnonymousFunctionExpressionSyntax Body, InvocationExpressionSyntax Call)>> groups)
    {
        foreach (var sites in groups)
        {
            if (!HasDistinctBodies(sites))
            {
                continue;
            }

            foreach (var (_, call) in sites)
            {
                Report(context, call);
            }
        }
    }

    private static bool HasDistinctBodies(List<(AnonymousFunctionExpressionSyntax Body, InvocationExpressionSyntax Call)> sites)
    {
        return sites.Exists(site => site.Body != sites[0].Body);
    }

    private static void Report(SyntaxNodeAnalysisContext context, InvocationExpressionSyntax call)
    {
        var expression = ((MemberAccessExpressionSyntax)call.Expression).Expression;
        context.ReportDiagnostic(Diagnostic.Create(Rule, call.GetLocation(), expression.ToString()));
    }

    private static ISymbol? SharedMutationReceiver(
        SyntaxNodeAnalysisContext context,
        AnonymousFunctionExpressionSyntax lambda,
        InvocationExpressionSyntax call)
    {
        if (UnlockedMutationAccess(call, lambda) is not { } access)
        {
            return null;
        }

        if (context.SemanticModel.GetSymbolInfo(call, context.CancellationToken).Symbol is not IMethodSymbol method
            || !IsNonConcurrentCollection(method.ContainingType))
        {
            return null;
        }

        var receiver = context.SemanticModel.GetSymbolInfo(access.Expression, context.CancellationToken).Symbol;
        return receiver is ILocalSymbol or IParameterSymbol or IFieldSymbol or IPropertySymbol
               && !IsDeclaredInside(receiver, lambda)
            ? receiver
            : null;
    }

    private static MemberAccessExpressionSyntax? UnlockedMutationAccess(
        InvocationExpressionSyntax call,
        AnonymousFunctionExpressionSyntax lambda)
    {
        return call.Expression is MemberAccessExpressionSyntax access
               && MutatingMethodNames.Contains(access.Name.Identifier.ValueText)
               && IsCapturedReceiver(access.Expression)
               && !IsInsideLock(call, lambda)
            ? access
            : null;
    }

    private static bool IsCapturedReceiver(ExpressionSyntax receiver)
    {
        return receiver is IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax };
    }

    private static bool IsNonConcurrentCollection(INamedTypeSymbol type)
    {
        return CollectionTypeNames.Contains(type.Name)
               && Namespaces.Equals(type.ContainingNamespace, "System.Collections.Generic");
    }

    private static bool IsInsideLock(SyntaxNode node, SyntaxNode boundary)
    {
        for (var current = node.Parent; current is not null && !ReferenceEquals(current, boundary); current = current.Parent)
        {
            if (current is LockStatementSyntax)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsDeclaredInside(ISymbol symbol, SyntaxNode lambda)
    {
        return symbol.DeclaringSyntaxReferences.Any(reference =>
            ReferenceEquals(reference.SyntaxTree, lambda.SyntaxTree)
            && lambda.Span.Contains(reference.Span));
    }
}
