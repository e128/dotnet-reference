using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace E128.Analyzers.Tests;

/// <summary>
///     The Roslyn assemblies that a test snippet needs when it models analyzer-author code.
/// </summary>
internal static class RoslynApiReferences
{
    internal static IEnumerable<MetadataReference> All { get; } =
    [
        MetadataReference.CreateFromFile(typeof(SemanticModel).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(CSharpSyntaxTree).Assembly.Location),
    ];
}
