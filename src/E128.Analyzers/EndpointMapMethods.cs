using System;
using System.Collections.Immutable;

namespace E128.Analyzers;

internal static class EndpointMapMethods
{
    internal const string MapFallbackName = "MapFallback";

    internal static readonly ImmutableArray<string> Names =
    [
        "Map",
        "MapGet",
        "MapPost",
        "MapPut",
        "MapDelete",
        "MapPatch",
        "MapMethods"
    ];

    internal static bool Contains(string name)
    {
        foreach (var candidate in Names)
        {
            if (string.Equals(candidate, name, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
