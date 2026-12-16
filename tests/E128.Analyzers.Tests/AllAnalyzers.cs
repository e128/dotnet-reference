using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Tests;

/// <summary>
///     The full analyzer set from the base and union assemblies. One list serves
///     every test that has to run all rules at once, so a new assembly reaches
///     each of those tests without a second edit.
/// </summary>
internal static class AllAnalyzers
{
    private static readonly Lazy<ImmutableArray<DiagnosticAnalyzer>> LazyInstances = new(CreateInstances);

    internal static ImmutableArray<DiagnosticAnalyzer> Instances => LazyInstances.Value;

    private static ImmutableArray<DiagnosticAnalyzer> CreateInstances()
    {
        Assembly[] assemblies =
        [
            typeof(Reliability.GeneratedRegexAnalyzer).Assembly,
            Assembly.Load("E128.Analyzers.Union"),
        ];

        var analyzers = ImmutableArray.CreateBuilder<DiagnosticAnalyzer>();
        foreach (var type in assemblies.SelectMany(LoadTypes))
        {
            if (type is not { IsAbstract: false, IsInterface: false }
                || !typeof(DiagnosticAnalyzer).IsAssignableFrom(type))
            {
                continue;
            }

            if (Create(type) is DiagnosticAnalyzer analyzer)
            {
                analyzers.Add(analyzer);
            }
        }

        return analyzers.ToImmutable();
    }

    private static object? Create(Type type)
    {
        return Activator.CreateInstance(type);
    }

    private static IEnumerable<Type> LoadTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            throw new InvalidOperationException(
                $"Type load failed for {assembly.GetName().Name}.",
                exception);
        }
    }
}
