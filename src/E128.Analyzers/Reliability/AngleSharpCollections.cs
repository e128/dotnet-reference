using System;
using Microsoft.CodeAnalysis;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Classifies the AngleSharp DOM collections that change during iteration.
/// </summary>
internal static class AngleSharpCollections
{
    internal static AngleSharpCollectionKind Classify(IMethodSymbol method)
    {
        if (!IsAngleSharpNamespace(method.ContainingType?.ContainingNamespace))
        {
            return AngleSharpCollectionKind.None;
        }

        if (string.Equals(method.Name, "QuerySelectorAll", StringComparison.Ordinal))
        {
            return AngleSharpCollectionKind.Static;
        }

        return string.Equals(method.Name, "GetElementsByTagName", StringComparison.Ordinal)
               || string.Equals(method.Name, "GetElementsByTagNameNS", StringComparison.Ordinal)
            ? AngleSharpCollectionKind.Live
            : AngleSharpCollectionKind.None;
    }

    internal static bool IsLiveAllProperty(IPropertySymbol property)
    {
        return string.Equals(property.Name, "All", StringComparison.Ordinal)
               && TypeSymbols.IsNamed(property.Type, "IHtmlAllCollection", "AngleSharp.Dom")
               && IsAngleSharpNamespace(property.ContainingType?.ContainingNamespace);
    }

    private static bool IsAngleSharpNamespace(INamespaceSymbol? ns)
    {
        var root = ns;
        while (root?.ContainingNamespace is { IsGlobalNamespace: false } parent)
        {
            root = parent;
        }

        return root is not null && string.Equals(root.Name, "AngleSharp", StringComparison.Ordinal);
    }
}
