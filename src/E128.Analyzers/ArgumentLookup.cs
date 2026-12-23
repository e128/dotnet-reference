using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers;

internal static class ArgumentLookup
{
    /// <summary>
    ///     Returns the argument bound to the parameter at <paramref name="ordinal" />, or null. The lookup uses
    ///     the parameter, not the array position, because named arguments can reorder the source.
    /// </summary>
    internal static IArgumentOperation? At(ImmutableArray<IArgumentOperation> arguments, int ordinal)
    {
        foreach (var argument in arguments)
        {
            if (argument.Parameter?.Ordinal == ordinal)
            {
                return argument;
            }
        }

        return null;
    }

    /// <summary>
    ///     Returns the argument bound to the parameter with the given name, or null.
    /// </summary>
    internal static IArgumentOperation? Named(ImmutableArray<IArgumentOperation> arguments, string parameterName)
    {
        foreach (var argument in arguments)
        {
            if (argument.Parameter is { } parameter && string.Equals(parameter.Name, parameterName, StringComparison.Ordinal))
            {
                return argument;
            }
        }

        return null;
    }
}
