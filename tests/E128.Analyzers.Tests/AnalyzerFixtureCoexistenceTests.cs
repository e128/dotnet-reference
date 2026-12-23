using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

/// <summary>
///     The analyzer crash net. Every base and union analyzer runs over every snippet that the
///     analyzer tests and the README carry, so a throw on a shape that another rule's test owns
///     still fails here. An analyzer exception disables the rule in a consumer build (AD0001).
/// </summary>
public sealed class AnalyzerFixtureCoexistenceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Category", "CI")]
    public async Task Analyzers_CoexistOnSharedFixtureBatches(bool useNetStandardReferences)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        IEnumerable<MetadataReference> references = useNetStandardReferences
            ? await ReferenceAssemblies.NetStandard.NetStandard20.ResolveAsync(LanguageNames.CSharp, cancellationToken)
            : HostReferences.All;
        var samples = await FixtureHarvest.ReadSamplesAsync(cancellationToken);
        Assert.NotEmpty(samples);

        var exceptions = new ConcurrentBag<string>();
        var options = new CompilationWithAnalyzersOptions(
            new AnalyzerOptions([]),
            (exception, analyzer, _) => exceptions.Add(
                analyzer.GetType().Name + ": " + exception.GetType().Name + " " + exception.Message),
            concurrentAnalysis: true,
            logAnalyzerExecutionTime: false,
            reportSuppressedDiagnostics: false);

        foreach (var batch in samples.Chunk(64))
        {
            var compilation = CSharpCompilation.Create("FixtureCoexistence", batch, references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));
            var diagnostics = await compilation.WithAnalyzers(AllAnalyzers.Instances, options)
                .GetAnalyzerDiagnosticsAsync(cancellationToken);
            Assert.DoesNotContain(diagnostics, static diagnostic => string.Equals(diagnostic.Id, "AD0001", StringComparison.Ordinal));
        }

        Assert.True(exceptions.IsEmpty, string.Join(Environment.NewLine, exceptions.Distinct(StringComparer.Ordinal)));
    }
}
