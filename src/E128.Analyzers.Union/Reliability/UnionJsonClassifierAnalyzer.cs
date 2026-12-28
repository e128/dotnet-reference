using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128437: Reports a union that a System.Text.Json call uses in the compilation when the
///     union has two or more object-shaped case types and no JsonUnion TypeClassifier attribute.
///     Serialization writes only the active case value, so deserialization of two object shapes
///     is ambiguous and throws.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnionJsonClassifierAnalyzer : DiagnosticAnalyzer
{
    private const int MinimumObjectCases = 2;

    internal const string DiagnosticId = UnionRuleIds.UnionJsonClassifier;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Union with multiple object-shaped cases has no JSON classifier",
        "Union '{0}' has {1} object-shaped cases and no JsonUnion TypeClassifier. System.Text.Json cannot pick a case when it reads an object.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        description: "A union with two or more object-shaped case types needs a JsonUnion TypeClassifier before System.Text.Json can deserialize it.",
        customTags: WellKnownDiagnosticTags.CompilationEnd);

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
            var jsonSerializer = start.Compilation.GetTypeByMetadataName("System.Text.Json.JsonSerializer");
            if (jsonSerializer is null)
            {
                return;
            }

            var candidates = new ConcurrentBag<(INamedTypeSymbol Type, Location Location, int Count)>();
            var used = new ConcurrentDictionary<ITypeSymbol, bool>(SymbolEqualityComparer.Default);

            start.RegisterSymbolAction(
                symbolContext => CollectCandidate(symbolContext, candidates),
                SymbolKind.NamedType);
            start.RegisterOperationAction(
                operationContext => CollectUsage(operationContext, jsonSerializer, used),
                OperationKind.Invocation);
            start.RegisterCompilationEndAction(
                endContext => Report(endContext, candidates, used));
        });
    }

    private static void CollectCandidate(
        SymbolAnalysisContext context,
        ConcurrentBag<(INamedTypeSymbol Type, Location Location, int Count)> candidates)
    {
        if (context.Symbol is not INamedTypeSymbol type || !IsCandidateUnion(type))
        {
            return;
        }

        var count = CountObjectCases(type);
        if (count < MinimumObjectCases || type.Locations.FirstOrDefault() is not { } location)
        {
            return;
        }

        candidates.Add((type, location, count));
    }

    private static bool IsCandidateUnion(INamedTypeSymbol type)
    {
        return type.TypeKind is TypeKind.Struct or TypeKind.Class
               && UnionTypes.IsUnion(type)
               && type.IsUnion
               && !HasTypeClassifier(type);
    }

    private static int CountObjectCases(INamedTypeSymbol type)
    {
        var count = 0;
        foreach (var caseType in type.UnionCaseTypes)
        {
            if (IsObjectShaped(caseType))
            {
                count++;
            }
        }

        return count;
    }

    private static void CollectUsage(
        OperationAnalysisContext context,
        INamedTypeSymbol jsonSerializer,
        ConcurrentDictionary<ITypeSymbol, bool> used)
    {
        if (context.Operation is not IInvocationOperation invocation
            || !SymbolEqualityComparer.Default.Equals(invocation.TargetMethod.ContainingType, jsonSerializer))
        {
            return;
        }

        foreach (var typeArgument in invocation.TargetMethod.TypeArguments)
        {
            CollectUnions(typeArgument, used);
        }

        foreach (var argument in invocation.Arguments)
        {
            if (argument.Value is ITypeOfOperation typeOf)
            {
                CollectUnions(typeOf.TypeOperand, used);
            }
        }
    }

    private static void CollectUnions(ITypeSymbol? type, ConcurrentDictionary<ITypeSymbol, bool> used)
    {
        if (type is null)
        {
            return;
        }

        var pending = new Stack<ITypeSymbol>();
        pending.Push(type);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (current is IArrayTypeSymbol array)
            {
                pending.Push(array.ElementType);
                continue;
            }

            if (current is not INamedTypeSymbol named)
            {
                continue;
            }

            if (named.IsUnion)
            {
                _ = used.TryAdd(named, true);
            }

            foreach (var typeArgument in named.TypeArguments)
            {
                pending.Push(typeArgument);
            }
        }
    }

    private static bool IsObjectShaped(ITypeSymbol type)
    {
        return type.IsReferenceType
               && type.SpecialType is not SpecialType.System_String
               && type is not IArrayTypeSymbol;
    }

    private static bool HasTypeClassifier(INamedTypeSymbol type)
    {
        foreach (var attribute in type.GetAttributes())
        {
            if (!TypeSymbols.IsNamed(attribute.AttributeClass, "JsonUnionAttribute", "System.Text.Json.Serialization"))
            {
                continue;
            }

            foreach (var named in attribute.NamedArguments)
            {
                if (string.Equals(named.Key, "TypeClassifier", StringComparison.Ordinal)
                    && named.Value.Kind is not TypedConstantKind.Error
                    && named.Value.Value is not null)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void Report(
        CompilationAnalysisContext context,
        ConcurrentBag<(INamedTypeSymbol Type, Location Location, int Count)> candidates,
        ConcurrentDictionary<ITypeSymbol, bool> used)
    {
        foreach (var (type, location, count) in candidates)
        {
            if (used.ContainsKey(type))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, location, type.Name, count));
            }
        }
    }
}
