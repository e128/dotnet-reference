using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace E128.Analyzers.Testing;

public sealed partial class LowValueTestAnalyzer
{
    private static readonly ImmutableHashSet<string> UnorderedResultMetadataNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "ISet`1",
        "IReadOnlySet`1",
        "IDictionary`2",
        "IReadOnlyDictionary`2",
        "IDictionary");

    private static bool OrderLock(TestFacts facts)
    {
        foreach (var assertion in facts.Assertions)
        {
            if (PinsExactOrderOnUnorderedResult(facts, assertion))
            {
                return true;
            }
        }

        return false;
    }

    private static bool PinsExactOrderOnUnorderedResult(TestFacts facts, AssertionFact assertion)
    {
        if (!string.Equals(assertion.Symbol.Name, "Equal", StringComparison.Ordinal))
        {
            return false;
        }

        var arguments = assertion.Invocation.ArgumentList.Arguments;

        if (arguments.Count < 2)
        {
            return false;
        }

        var actualType = facts.Model.GetTypeInfo(arguments[1].Expression, facts.CancellationToken).Type;
        return IsSetOrDictionary(actualType);
    }

    private static bool IsOrderedByDefinition(ITypeSymbol type)
    {
        var name = type.OriginalDefinition.MetadataName;

        return name.StartsWith("Sorted", StringComparison.Ordinal)
               || name.StartsWith("ImmutableSorted", StringComparison.Ordinal);
    }

    private static bool IsSetOrDictionary(ITypeSymbol? type)
    {
        if (type is null || IsOrderedByDefinition(type))
        {
            return false;
        }

        if (UnorderedResultMetadataNames.Contains(type.OriginalDefinition.MetadataName))
        {
            return true;
        }

        foreach (var iface in type.AllInterfaces)
        {
            if (UnorderedResultMetadataNames.Contains(iface.OriginalDefinition.MetadataName))
            {
                return true;
            }
        }

        return false;
    }
}
