using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace E128.Analyzers.Security;

/// <summary>
///     Resolves the post-quantum types and the private-key import methods that accept key material.
/// </summary>
internal static class PostQuantumImportSinks
{
    internal const string MlKem = "System.Security.Cryptography.MLKem";
    internal const string MlDsa = "System.Security.Cryptography.MLDsa";

    internal static readonly string[] TypeNames =
    [
        MlKem,
        MlDsa,
        "System.Security.Cryptography.SlhDsa",
        "System.Security.Cryptography.CompositeMLDsa"
    ];

    /// <summary>
    ///     The RSA and DSA method names that sign data. E128379 and the post-quantum migration rule read
    ///     this one set.
    /// </summary>
    internal static readonly ImmutableHashSet<string> SigningMethods =
        ImmutableHashSet.Create(StringComparer.Ordinal, "SignData", "TrySignData", "SignHash", "TrySignHash");

    internal static ImmutableArray<INamedTypeSymbol> Resolve(Compilation compilation)
    {
        var builder = ImmutableArray.CreateBuilder<INamedTypeSymbol>();

        foreach (var name in TypeNames)
        {
            builder.AddRange(MetadataTypes.Find(compilation, name));
        }

        return builder.ToImmutable();
    }

    internal static bool IsImportSink(IMethodSymbol method, ImmutableArray<INamedTypeSymbol> types)
    {
        return MetadataTypes.Contains(types, method.ContainingType)
               && method.Name.StartsWith("Import", StringComparison.Ordinal)
               && method.Name.IndexOf("Private", StringComparison.Ordinal) >= 0;
    }
}
