using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128475: Reports <c lang="csharp">ToFrozenDictionary()</c> or <c lang="csharp">ToFrozenSet()</c> with no
///     comparer argument when the source collection was built with a comparer that is not the default. The
///     frozen copy uses <c lang="csharp">EqualityComparer&lt;T&gt;.Default</c> and ignores the source comparer,
///     so a key that matched in the source can miss in the copy.
/// </summary>
/// <remarks>
///     The source must be a <c lang="csharp">Dictionary</c>, <c lang="csharp">ConcurrentDictionary</c>, or
///     <c lang="csharp">HashSet</c> creation, inline or in the initializer of a readonly field or an
///     unreassigned local. A source with an unknown comparer stays silent.
///     <c lang="csharp">StringComparer.Ordinal</c> on a string key matches the default and stays silent.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class FrozenConversionComparerAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128475";

    private const string ToFrozenDictionaryName = "ToFrozenDictionary";
    private const string ToFrozenSetName = "ToFrozenSet";
    private const int SourceAndComparerParameterCount = 2;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Frozen conversion drops the source comparer",
        "{0}() ignores the comparer of the source {1}. Pass the source comparer as the argument.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "ToFrozenDictionary and ToFrozenSet use EqualityComparer<T>.Default when the call passes no comparer. "
        + "They do not read the comparer of the source collection. A source built with "
        + "StringComparer.OrdinalIgnoreCase or a custom comparer gives a frozen copy with different lookup "
        + "results. Pass the source Comparer property, for example set.ToFrozenSet(set.Comparer).");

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
            var frozenDictionary = MetadataTypes.Find(compilation, "System.Collections.Frozen.FrozenDictionary");
            var frozenSet = MetadataTypes.Find(compilation, "System.Collections.Frozen.FrozenSet");
            if (frozenDictionary.IsEmpty && frozenSet.IsEmpty)
            {
                return;
            }

            var types = new ConversionTypes(
                frozenDictionary,
                frozenSet,
                MetadataTypes.Find(compilation, CollectionComparers.Dictionary)
                    .AddRange(MetadataTypes.Find(compilation, CollectionComparers.ConcurrentDictionary)),
                MetadataTypes.Find(compilation, CollectionComparers.HashSet),
                MetadataTypes.Find(compilation, CollectionComparers.EqualityComparerInterface),
                MetadataTypes.Find(compilation, CollectionComparers.EqualityComparerClass),
                MetadataTypes.Find(compilation, CollectionComparers.StringComparer));

            start.RegisterOperationAction(operation => Analyze(operation, types), OperationKind.Invocation);
        });
    }

    private static void Analyze(OperationAnalysisContext context, ConversionTypes types)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;

        if (method.Parameters.Length is not SourceAndComparerParameterCount
            || SourceCollections(method, types) is not { IsDefaultOrEmpty: false } sources
            || FindArgument(invocation, 1) is not { ArgumentKind: ArgumentKind.DefaultValue }
            || FindArgument(invocation, 0) is not { } source
            || CollectionComparers.FindCreation(source.Value) is not { Type: INamedTypeSymbol { TypeArguments.Length: > 0 } created } creation
            || !MetadataTypes.ContainsOriginalDefinition(sources, created)
            || CollectionComparers.FindComparerArgument(creation, types.EqualityComparerInterface) is not { } sourceComparer
            || IsDefaultFor(sourceComparer, created.TypeArguments[0], types))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.Syntax.GetLocation(), method.Name, created.Name));
    }

    private static ImmutableArray<INamedTypeSymbol> SourceCollections(IMethodSymbol method, ConversionTypes types)
    {
        if (string.Equals(method.Name, ToFrozenDictionaryName, StringComparison.Ordinal)
            && MetadataTypes.Contains(types.FrozenDictionary, method.ContainingType))
        {
            return types.Dictionaries;
        }

        return string.Equals(method.Name, ToFrozenSetName, StringComparison.Ordinal)
               && MetadataTypes.Contains(types.FrozenSet, method.ContainingType)
            ? types.HashSets
            : [];
    }

    private static IArgumentOperation? FindArgument(IInvocationOperation invocation, int ordinal)
    {
        foreach (var argument in invocation.Arguments)
        {
            if (argument.Parameter?.Ordinal == ordinal)
            {
                return argument;
            }
        }

        return null;
    }

    private static bool IsDefaultFor(IOperation comparer, ITypeSymbol keyType, ConversionTypes types)
    {
        return CollectionComparers.IsDefault(comparer, types.EqualityComparerClass)
               || (keyType.SpecialType is SpecialType.System_String
                   && string.Equals(
                       CollectionComparers.StringComparerPropertyName(comparer, types.StringComparer),
                       "Ordinal",
                       StringComparison.Ordinal));
    }

    private sealed class ConversionTypes
    {
        public ConversionTypes(
            ImmutableArray<INamedTypeSymbol> frozenDictionary,
            ImmutableArray<INamedTypeSymbol> frozenSet,
            ImmutableArray<INamedTypeSymbol> dictionaries,
            ImmutableArray<INamedTypeSymbol> hashSets,
            ImmutableArray<INamedTypeSymbol> equalityComparerInterface,
            ImmutableArray<INamedTypeSymbol> equalityComparerClass,
            ImmutableArray<INamedTypeSymbol> stringComparer)
        {
            FrozenDictionary = frozenDictionary;
            FrozenSet = frozenSet;
            Dictionaries = dictionaries;
            HashSets = hashSets;
            EqualityComparerInterface = equalityComparerInterface;
            EqualityComparerClass = equalityComparerClass;
            StringComparer = stringComparer;
        }

        public ImmutableArray<INamedTypeSymbol> FrozenDictionary { get; }

        public ImmutableArray<INamedTypeSymbol> FrozenSet { get; }

        public ImmutableArray<INamedTypeSymbol> Dictionaries { get; }

        public ImmutableArray<INamedTypeSymbol> HashSets { get; }

        public ImmutableArray<INamedTypeSymbol> EqualityComparerInterface { get; }

        public ImmutableArray<INamedTypeSymbol> EqualityComparerClass { get; }

        public ImmutableArray<INamedTypeSymbol> StringComparer { get; }
    }
}
