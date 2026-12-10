using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128329: A positional LINQ selection reads an unordered dictionary or set. Ported
///     from Meridian.Analyzer MER0043.
/// </summary>
/// <remarks>
///     A dictionary or set publishes no order. A caller that reads the first, last, or nth
///     item gets a value that can change between runs. The rule stays silent after an
///     ordering step in the same chain.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnorderedCollectionPositionalSelectionAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128329";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Positional selection from an unordered collection",
        "A dictionary or set has no stable order",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Add an ordering step before the positional selection.");

    private static readonly ImmutableHashSet<string> SelectorNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "First",
        "FirstOrDefault",
        "Last",
        "LastOrDefault",
        "ElementAt",
        "ElementAtOrDefault",
        "Take",
        "Skip");

    private static readonly ImmutableHashSet<string> OrderingNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "OrderBy",
        "OrderByDescending",
        "ThenBy",
        "ThenByDescending",
        "Order",
        "OrderDescending",
        "Reverse");

    private static readonly ImmutableHashSet<string> UnorderedTypeNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "System.Collections.Generic.Dictionary<TKey, TValue>",
        "System.Collections.Generic.IDictionary<TKey, TValue>",
        "System.Collections.Generic.IReadOnlyDictionary<TKey, TValue>",
        "System.Collections.Concurrent.ConcurrentDictionary<TKey, TValue>",
        "System.Collections.Generic.HashSet<T>",
        "System.Collections.Generic.ISet<T>",
        "System.Collections.Generic.IReadOnlySet<T>");

    private static readonly ImmutableHashSet<string> OrderedTypeNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "System.Collections.Generic.SortedDictionary<TKey, TValue>",
        "System.Collections.Generic.SortedSet<T>",
        "System.Collections.Immutable.ImmutableSortedDictionary<TKey, TValue>",
        "System.Collections.Immutable.ImmutableSortedSet<T>");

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
        context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (invocation.Expression is not MemberAccessExpressionSyntax access
            || !SelectorNames.Contains(access.Name.Identifier.ValueText)
            || HasOrdering(invocation)
            || !ReadsUnorderedSource(access.Expression, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    private static bool HasOrdering(InvocationExpressionSyntax invocation)
    {
        ExpressionSyntax current = invocation;
        while (current is InvocationExpressionSyntax chain
               && chain.Expression is MemberAccessExpressionSyntax access)
        {
            if (OrderingNames.Contains(access.Name.Identifier.ValueText))
            {
                return true;
            }

            current = access.Expression;
        }

        return false;
    }

    private static bool ReadsUnorderedSource(
        ExpressionSyntax source,
        SyntaxNodeAnalysisContext context)
    {
        if (source is MemberAccessExpressionSyntax access
            && (string.Equals(access.Name.Identifier.ValueText, "Keys", StringComparison.Ordinal)
                || string.Equals(access.Name.Identifier.ValueText, "Values", StringComparison.Ordinal)))
        {
            return IsUnorderedType(context.SemanticModel.GetTypeInfo(access.Expression, context.CancellationToken).Type);
        }

        return IsUnorderedType(context.SemanticModel.GetTypeInfo(source, context.CancellationToken).Type);
    }

    private static bool IsUnorderedType(ITypeSymbol? type)
    {
        if (type is null)
        {
            return false;
        }

        if (MatchesTypeSet(type, OrderedTypeNames))
        {
            return false;
        }

        return MatchesTypeSet(type, UnorderedTypeNames);
    }

    private static bool MatchesTypeSet(ITypeSymbol type, ImmutableHashSet<string> names)
    {
        if (type is INamedTypeSymbol named
            && named.IsGenericType
            && names.Contains(named.OriginalDefinition.ToDisplayString()))
        {
            return true;
        }

        foreach (var @interface in type.AllInterfaces)
        {
            if (@interface.IsGenericType
                && names.Contains(@interface.OriginalDefinition.ToDisplayString()))
            {
                return true;
            }
        }

        return false;
    }
}
