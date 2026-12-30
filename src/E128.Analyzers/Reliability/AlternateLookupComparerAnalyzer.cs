using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128476: Reports <c lang="csharp">GetAlternateLookup&lt;TAlternate&gt;()</c> on a
///     <c lang="csharp">Dictionary</c>, <c lang="csharp">ConcurrentDictionary</c>, or <c lang="csharp">HashSet</c>
///     whose comparer cannot compare the alternate key. The call throws
///     <c lang="csharp">InvalidOperationException</c> every time it runs.
/// </summary>
/// <remarks>
///     The collection must be a creation, inline or in the initializer of a readonly field or an unreassigned
///     local, so its comparer is known. The rule reports three proven shapes: a comparer created with
///     <c lang="csharp">new</c> whose type does not implement
///     <c lang="csharp">IAlternateEqualityComparer&lt;TAlternate, TKey&gt;</c>, the default comparer of a key
///     that is not a string, and a default or <c lang="csharp">StringComparer</c> comparer of a string key with
///     an alternate type other than <c lang="csharp">ReadOnlySpan&lt;char&gt;</c>. Every built-in
///     <c lang="csharp">StringComparer</c>, culture-aware ones included, supports
///     <c lang="csharp">ReadOnlySpan&lt;char&gt;</c> on .NET 10 and .NET 11, so those stay silent.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AlternateLookupComparerAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128476";

    private const string GetAlternateLookupName = "GetAlternateLookup";
    private const int AlternateComparerArity = 2;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Alternate lookup comparer does not support the alternate key",
        "GetAlternateLookup<{0}>() throws InvalidOperationException because the comparer of this {1} does not implement IAlternateEqualityComparer<{0}, {2}>",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "GetAlternateLookup checks the collection comparer at run time and throws when the comparer does not "
        + "implement IAlternateEqualityComparer<TAlternate, TKey>. The default comparer supports only "
        + "ReadOnlySpan<char> for a string key and no alternate key for other key types. A custom comparer "
        + "supports an alternate key only when it implements the interface. Implement the interface on the "
        + "comparer, or call TryGetAlternateLookup and handle the false result.");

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
            var compilation = start.Compilation;
            var alternateComparer = MetadataTypes.Find(compilation, "System.Collections.Generic.IAlternateEqualityComparer`2");
            var readOnlySpan = MetadataTypes.Find(compilation, "System.ReadOnlySpan`1");
            if (alternateComparer.IsEmpty || readOnlySpan.IsEmpty)
            {
                return;
            }

            var types = new LookupTypes(
                MetadataTypes.Find(compilation, CollectionComparers.Dictionary)
                    .AddRange(MetadataTypes.Find(compilation, CollectionComparers.ConcurrentDictionary))
                    .AddRange(MetadataTypes.Find(compilation, CollectionComparers.HashSet)),
                alternateComparer,
                readOnlySpan,
                MetadataTypes.Find(compilation, CollectionComparers.EqualityComparerInterface),
                MetadataTypes.Find(compilation, CollectionComparers.EqualityComparerClass),
                MetadataTypes.Find(compilation, CollectionComparers.StringComparer));

            start.RegisterOperationAction(operation => Analyze(operation, types), OperationKind.Invocation);
        });
    }

    private static void Analyze(OperationAnalysisContext context, LookupTypes types)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;

        if (!string.Equals(method.Name, GetAlternateLookupName, StringComparison.Ordinal)
            || method.TypeArguments.Length is not 1
            || !MetadataTypes.ContainsOriginalDefinition(types.Collections, method.ContainingType)
            || CollectionComparers.FindCreation(invocation.Instance) is not { Type: INamedTypeSymbol { TypeArguments.Length: > 0 } created } creation
            || !MetadataTypes.ContainsOriginalDefinition(types.Collections, created))
        {
            return;
        }

        var alternate = method.TypeArguments[0];
        var key = created.TypeArguments[0];
        if (!Throws(CollectionComparers.FindComparerArgument(creation, types.EqualityComparerInterface), alternate, key, types))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            invocation.Syntax.GetLocation(),
            alternate.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
            created.Name,
            key.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
    }

    private static bool Throws(IOperation? comparer, ITypeSymbol alternate, ITypeSymbol key, LookupTypes types)
    {
        if (comparer is null
            || CollectionComparers.IsDefault(comparer, types.EqualityComparerClass)
            || CollectionComparers.StringComparerPropertyName(comparer, types.StringComparer) is not null)
        {
            return key is not ITypeParameterSymbol && alternate is not ITypeParameterSymbol
                   && (key.SpecialType is not SpecialType.System_String || !IsReadOnlySpanOfChar(alternate, types));
        }

        return comparer is IObjectCreationOperation { Type: { } comparerType }
               && !ImplementsAlternateComparer(comparerType, alternate, key, types);
    }

    private static bool IsReadOnlySpanOfChar(ITypeSymbol alternate, LookupTypes types)
    {
        return alternate is INamedTypeSymbol { TypeArguments.Length: 1 } span
               && MetadataTypes.ContainsOriginalDefinition(types.ReadOnlySpan, span)
               && span.TypeArguments[0].SpecialType is SpecialType.System_Char;
    }

    private static bool ImplementsAlternateComparer(
        ITypeSymbol comparerType,
        ITypeSymbol alternate,
        ITypeSymbol key,
        LookupTypes types)
    {
        foreach (var candidate in comparerType.AllInterfaces)
        {
            if (MetadataTypes.ContainsOriginalDefinition(types.AlternateComparer, candidate)
                && candidate.TypeArguments.Length is AlternateComparerArity
                && SymbolEqualityComparer.Default.Equals(candidate.TypeArguments[0], alternate)
                && SymbolEqualityComparer.Default.Equals(candidate.TypeArguments[1], key))
            {
                return true;
            }
        }

        return false;
    }

    private sealed class LookupTypes
    {
        public LookupTypes(
            ImmutableArray<INamedTypeSymbol> collections,
            ImmutableArray<INamedTypeSymbol> alternateComparer,
            ImmutableArray<INamedTypeSymbol> readOnlySpan,
            ImmutableArray<INamedTypeSymbol> equalityComparerInterface,
            ImmutableArray<INamedTypeSymbol> equalityComparerClass,
            ImmutableArray<INamedTypeSymbol> stringComparer)
        {
            Collections = collections;
            AlternateComparer = alternateComparer;
            ReadOnlySpan = readOnlySpan;
            EqualityComparerInterface = equalityComparerInterface;
            EqualityComparerClass = equalityComparerClass;
            StringComparer = stringComparer;
        }

        public ImmutableArray<INamedTypeSymbol> Collections { get; }

        public ImmutableArray<INamedTypeSymbol> AlternateComparer { get; }

        public ImmutableArray<INamedTypeSymbol> ReadOnlySpan { get; }

        public ImmutableArray<INamedTypeSymbol> EqualityComparerInterface { get; }

        public ImmutableArray<INamedTypeSymbol> EqualityComparerClass { get; }

        public ImmutableArray<INamedTypeSymbol> StringComparer { get; }
    }
}
