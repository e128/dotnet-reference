using System;
using System.Collections.Immutable;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Reads the comparer that a hashed collection was built with. The frozen conversion rule and the
///     alternate lookup comparer rule share this proof, so both rules accept the same creation shapes.
/// </summary>
internal static class CollectionComparers
{
    internal const string EqualityComparerInterface = "System.Collections.Generic.IEqualityComparer`1";
    internal const string EqualityComparerClass = "System.Collections.Generic.EqualityComparer`1";
    internal const string StringComparer = "System.StringComparer";
    internal const string Dictionary = "System.Collections.Generic.Dictionary`2";
    internal const string ConcurrentDictionary = "System.Collections.Concurrent.ConcurrentDictionary`2";
    internal const string HashSet = "System.Collections.Generic.HashSet`1";

    /// <summary>
    ///     Returns the object creation that built <paramref name="source" />: an inline creation, or the
    ///     initializer of a readonly field or an unreassigned local. Returns null for every other source,
    ///     because its comparer is unknown.
    /// </summary>
    internal static IObjectCreationOperation? FindCreation(IOperation? source)
    {
        source = OperationUnwrapper.Conversions(source);

        return source as IObjectCreationOperation
               ?? OperationUnwrapper.Conversions(FipsSymbolHelpers.ResolveInitializer(source)) as IObjectCreationOperation;
    }

    /// <summary>
    ///     Returns the comparer argument of a collection constructor with its conversions stripped, or null
    ///     when the constructor takes no comparer.
    /// </summary>
    internal static IOperation? FindComparerArgument(
        IObjectCreationOperation creation,
        ImmutableArray<INamedTypeSymbol> equalityComparerInterface)
    {
        foreach (var argument in creation.Arguments)
        {
            if (argument.Parameter is { } parameter
                && MetadataTypes.ContainsOriginalDefinition(equalityComparerInterface, parameter.Type))
            {
                return OperationUnwrapper.Conversions(argument.Value);
            }
        }

        return null;
    }

    /// <summary>
    ///     Returns true when the comparer is a null constant, a default literal, or
    ///     <c lang="csharp">EqualityComparer&lt;T&gt;.Default</c>. The collection then uses its default comparer.
    /// </summary>
    internal static bool IsDefault(IOperation comparer, ImmutableArray<INamedTypeSymbol> equalityComparerClass)
    {
        return comparer is IDefaultValueOperation
               || comparer.ConstantValue is { HasValue: true, Value: null }
               || (comparer is IPropertyReferenceOperation { Property: { IsStatic: true } property }
                   && string.Equals(property.Name, "Default", StringComparison.Ordinal)
                   && MetadataTypes.ContainsOriginalDefinition(equalityComparerClass, property.ContainingType));
    }

    /// <summary>
    ///     Returns the property name when the comparer is a static property of
    ///     <c lang="csharp">StringComparer</c>, such as <c lang="csharp">StringComparer.Ordinal</c>.
    /// </summary>
    internal static string? StringComparerPropertyName(IOperation comparer, ImmutableArray<INamedTypeSymbol> stringComparer)
    {
        return comparer is IPropertyReferenceOperation { Property: { IsStatic: true } property }
               && MetadataTypes.Contains(stringComparer, property.ContainingType)
            ? property.Name
            : null;
    }
}
