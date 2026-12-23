using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers;

internal static class MetadataTypes
{
    internal const string Unsafe = "System.Runtime.CompilerServices.Unsafe";

    private static readonly ConditionalWeakTable<Compilation, ConcurrentDictionary<string, ImmutableArray<INamedTypeSymbol>>> TypeCache = new();

    /// <summary>
    ///     Returns every type with the metadata name. GetTypeByMetadataName returns null when two
    ///     referenced assemblies define the same name, which would silently turn a rule off.
    /// </summary>
    internal static ImmutableArray<INamedTypeSymbol> Find(Compilation compilation, string metadataName)
    {
        var cache = TypeCache.GetValue(
            compilation,
            static _ => new ConcurrentDictionary<string, ImmutableArray<INamedTypeSymbol>>(StringComparer.Ordinal));
        return cache.GetOrAdd(metadataName, compilation.GetTypesByMetadataName);
    }

    internal static bool Contains(ImmutableArray<INamedTypeSymbol> types, ISymbol? candidate)
    {
        if (candidate is null)
        {
            return false;
        }

        foreach (var type in types)
        {
            if (SymbolEqualityComparer.Default.Equals(type, candidate))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Returns true when any type with the metadata name declares a method named
    ///     <paramref name="methodName" />.
    /// </summary>
    internal static bool HasMethod(Compilation compilation, string metadataName, string methodName)
    {
        foreach (var type in Find(compilation, metadataName))
        {
            foreach (var member in type.GetMembers(methodName))
            {
                if (member is IMethodSymbol)
                {
                    return true;
                }
            }
        }

        return false;
    }

    internal static bool ContainsOriginalDefinition(ImmutableArray<INamedTypeSymbol> types, ITypeSymbol? candidate)
    {
        return candidate is not null && Contains(types, candidate.OriginalDefinition);
    }

    /// <summary>
    ///     Registers one syntax action that runs against every type carrying the metadata name.
    ///     An ambiguous name keeps every match, so the rule still runs.
    /// </summary>
    internal static void RegisterForType(
        CompilationStartAnalysisContext context,
        string metadataName,
        Action<SyntaxNodeAnalysisContext, INamedTypeSymbol> action,
        params SyntaxKind[] syntaxKinds)
    {
        var types = Find(context.Compilation, metadataName);
        if (types.IsEmpty)
        {
            return;
        }

        context.RegisterSyntaxNodeAction(
            nodeContext =>
            {
                foreach (var type in types)
                {
                    action(nodeContext, type);
                }
            },
            syntaxKinds);
    }

    /// <summary>
    ///     Registers one syntax action with every type whose metadata name resolves, and returns
    ///     true. Returns false and registers nothing when the name has no match, so the caller
    ///     bails as one decision.
    /// </summary>
    internal static bool TryRegisterForTypes(
        CompilationStartAnalysisContext context,
        string metadataName,
        Action<SyntaxNodeAnalysisContext, ImmutableArray<INamedTypeSymbol>> action,
        params SyntaxKind[] syntaxKinds)
    {
        var types = Find(context.Compilation, metadataName);
        if (types.IsEmpty)
        {
            return false;
        }

        context.RegisterSyntaxNodeAction(nodeContext => action(nodeContext, types), syntaxKinds);
        return true;
    }

    /// <summary>
    ///     Registers one syntax action with one group of types per metadata name, in name order,
    ///     and returns true. A name that resolves more than once fills its own group, so index
    ///     <c lang="csharp">n</c> always holds the matches of name <c lang="csharp">n</c>. Returns false and registers nothing
    ///     when any name has no match, so a rule that needs several types skips them together.
    /// </summary>
    internal static bool TryRegisterForTypes(
        CompilationStartAnalysisContext context,
        string[] metadataNames,
        Action<SyntaxNodeAnalysisContext, ImmutableArray<ImmutableArray<INamedTypeSymbol>>> action,
        params SyntaxKind[] syntaxKinds)
    {
        var builder = ImmutableArray.CreateBuilder<ImmutableArray<INamedTypeSymbol>>(metadataNames.Length);
        foreach (var metadataName in metadataNames)
        {
            var types = Find(context.Compilation, metadataName);
            if (types.IsEmpty)
            {
                return false;
            }

            builder.Add(types);
        }

        var resolved = builder.MoveToImmutable();
        context.RegisterSyntaxNodeAction(nodeContext => action(nodeContext, resolved), syntaxKinds);
        return true;
    }
}
