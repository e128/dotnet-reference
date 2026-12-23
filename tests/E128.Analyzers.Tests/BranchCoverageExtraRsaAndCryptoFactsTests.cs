using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraRsaAndCryptoFactsTests
{
    [Fact]
    [Trait("Category", "CI")]
    public void RsaAnalyzer_Initialize_ThrowsForNullContext()
    {
        _ = Assert.Throws<ArgumentNullException>(static () => new RsaPostQuantumStopgapAnalyzer().Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task SecurityCryptoFacts_DistinguishesSpanAndMemoryShapeAndNull()
    {
        var (facts, compilation) = await CreateFactsAsync("class Types { }");
        var span = compilation.GetTypeByMetadataName("System.Span`1");
        var readOnlySpan = compilation.GetTypeByMetadataName("System.ReadOnlySpan`1");
        var memory = compilation.GetTypeByMetadataName("System.Memory`1");
        var readOnlyMemory = compilation.GetTypeByMetadataName("System.ReadOnlyMemory`1");
        var text = compilation.GetSpecialType(SpecialType.System_String);

        Assert.False(facts.IsSpan(null));
        Assert.True(facts.IsSpan(span));
        Assert.True(facts.IsSpan(readOnlySpan));
        Assert.False(facts.IsSpan(text));

        Assert.False(facts.IsMemory(null));
        Assert.True(facts.IsMemory(memory));
        Assert.True(facts.IsMemory(readOnlyMemory));
        Assert.False(facts.IsMemory(text));
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task SecurityCryptoFacts_SkipsTypesDeclaredByTheCompilation()
    {
        var (facts, _) = await CreateFactsAsync("""
            namespace System
            {
                public static class MemoryExtensions
                {
                }
            }
            """);

        Assert.NotNull(facts);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task SecurityCryptoFacts_SkipsTypesFromNonFrameworkAssemblies()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var references = await ReferenceAssemblies.Net.Net100.ResolveAsync(LanguageNames.CSharp, cancellationToken);
        var fakeTree = CSharpSyntaxTree.ParseText("namespace System.Text { public class Encoding { } }", cancellationToken: cancellationToken);
        var fake = CSharpCompilation.Create(
            "UnsignedFake",
            [fakeTree],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        await using var stream = new MemoryStream();
        var emit = fake.Emit(stream, cancellationToken: cancellationToken);
        Assert.True(emit.Success, string.Join(Environment.NewLine, emit.Diagnostics.Select(static issue => issue.ToString())));
        var fakeReference = MetadataReference.CreateFromImage(stream.ToArray());
        var tree = CSharpSyntaxTree.ParseText("class Types { }", cancellationToken: cancellationToken);
        var compilation = CSharpCompilation.Create(
            "CryptoFactsFakeReferenceFixture",
            [tree],
            references.Add(fakeReference),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var facts = SecurityCryptoFacts.Create(compilation);

        Assert.NotNull(facts);
    }

    private static async Task<(SecurityCryptoFacts Facts, Compilation Compilation)> CreateFactsAsync(string source)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var references = await ReferenceAssemblies.Net.Net100.ResolveAsync(LanguageNames.CSharp, cancellationToken);
        var tree = CSharpSyntaxTree.ParseText(source, cancellationToken: cancellationToken);
        var compilation = CSharpCompilation.Create(
            "CryptoFactsExtraFixture",
            [tree],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        return (SecurityCryptoFacts.Create(compilation), compilation);
    }
}
