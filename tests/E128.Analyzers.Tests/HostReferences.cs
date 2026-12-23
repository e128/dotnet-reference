using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace E128.Analyzers.Tests;

/// <summary>
///     The metadata references of the test host, read from the trusted platform assemblies. Every test
///     that compiles repository sources against the running framework shares this one list.
/// </summary>
internal static class HostReferences
{
    internal static ImmutableArray<MetadataReference> All { get; } = Load();

    private static ImmutableArray<MetadataReference> Load()
    {
        if (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is not string trusted)
        {
            throw new InvalidOperationException("The runtime does not expose TRUSTED_PLATFORM_ASSEMBLIES.");
        }

        return [.. trusted
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(static path => (MetadataReference)MetadataReference.CreateFromFile(path))];
    }
}
