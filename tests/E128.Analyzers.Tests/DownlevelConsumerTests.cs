using System.Threading.Tasks;
using E128.Analyzers.Performance;
using E128.Analyzers.Style;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

/// <summary>
///     Runs the rules that suggest a newer API against .NET 8 and .NET 9 consumer reference
///     sets. The package ships to consumers of any target framework, so a rule must stay silent
///     when the suggested API is absent and a fixer must emit code that compiles there.
///     The sets come from <see cref="TestReferences" /> so E128062 stays quiet.
/// </summary>
public sealed class DownlevelConsumerTests
{
    private const string AlternateLookupSource = """
        using System;
        using System.Collections.Generic;

        class C
        {
            private readonly Dictionary<string, int> _cache = new();

            int Lookup(ReadOnlySpan<char> key)
            {
                return _cache[new string(key)];
            }
        }
        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task AlternateLookup_StaysSilent_OnANet8Consumer()
    {
        return AnalyzerTestRunner.VerifyAsync<AlternateLookupAnalyzer>(
            AlternateLookupSource,
            options: new AnalyzerTestOptions { References = TestReferences.Net80Consumer });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AlternateLookup_Reports_OnANet9Consumer()
    {
        return AnalyzerTestRunner.VerifyAsync<AlternateLookupAnalyzer>(
            AlternateLookupSource.Replace("new string(key)", "{|E128133:new string(key)|}", System.StringComparison.Ordinal),
            options: new AnalyzerTestOptions { References = TestReferences.Net90Consumer });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AlternateLookup_FixCompiles_OnANet9Consumer()
    {
        return CodeFixTestRunner.RunAsync<AlternateLookupAnalyzer, AlternateLookupCodeFixProvider>(
            AlternateLookupSource.Replace("new string(key)", "{|E128133:new string(key)|}", System.StringComparison.Ordinal),
            AlternateLookupSource.Replace("_cache[new string(key)]", "_cache.GetAlternateLookup<ReadOnlySpan<char>>()[key]", System.StringComparison.Ordinal),
            TestReferences.Net90Consumer);
    }

    [Theory]
    [InlineData("net8.0")]
    [InlineData("net9.0")]
    [Trait("Category", "CI")]
    public Task FrozenCollection_FixCompiles_OnOlderConsumers(string framework)
    {
        var references = Consumer(framework);
        return CodeFixTestRunner.RunAsync<StaticReadonlyFrozenCollectionAnalyzer, StaticReadonlyFrozenCollectionCodeFixProvider>(
            """
            using System.Collections.Generic;
            class C
            {
                private static readonly {|E128027:HashSet<string> Tags = new() { "a", "b" }|};
            }
            """,
            """
            using System.Collections.Frozen;
            using System.Collections.Generic;
            class C
            {
                private static readonly FrozenSet<string> Tags = new HashSet<string>() { "a", "b" }.ToFrozenSet();
            }
            """,
            references);
    }

    [Theory]
    [InlineData("net8.0")]
    [InlineData("net9.0")]
    [Trait("Category", "CI")]
    public Task IndexOfAnyToSearchValues_FixCompiles_OnOlderConsumers(string framework)
    {
        var references = Consumer(framework);
        return CodeFixTestRunner.RunAsync<IndexOfAnyToSearchValuesAnalyzer, IndexOfAnyToSearchValuesCodeFixProvider>(
            """
            class C
            {
                void M(string path)
                {
                    var i = {|E128102:path.IndexOfAny(new[] { '/', '\\' })|};
                }
            }
            """,
            """
            using System;

            class C
            {
                private static readonly System.Buffers.SearchValues<char> _pathChars = System.Buffers.SearchValues.Create("/\\");

                void M(string path)
                {
                    var i = path.AsSpan().IndexOfAny(_pathChars);
                }
            }
            """,
            references);
    }

    [Theory]
    [InlineData("net8.0")]
    [InlineData("net9.0")]
    [Trait("Category", "CI")]
    public Task WallClockElapsed_FixCompiles_OnOlderConsumers(string framework)
    {
        var references = Consumer(framework);
        return CodeFixTestRunner.RunAsync<WallClockElapsedAnalyzer, WallClockElapsedCodeFixProvider>(
            """
            using System;
            using System.Diagnostics;
            using System.Threading.Tasks;

            class C
            {
                async Task<TimeSpan> M()
                {
                    var start = {|E128398:DateTimeOffset.UtcNow|};
                    await Task.Delay(1);
                    var d = DateTimeOffset.UtcNow - start;
                    return d;
                }
            }
            """,
            """
            using System;
            using System.Diagnostics;
            using System.Threading.Tasks;

            class C
            {
                async Task<TimeSpan> M()
                {
                    var start = Stopwatch.GetTimestamp();
                    await Task.Delay(1);
                    var d = Stopwatch.GetElapsedTime(start);
                    return d;
                }
            }
            """,
            references,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Theory]
    [InlineData("net8.0")]
    [InlineData("net9.0")]
    [Trait("Category", "CI")]
    public Task Sha256CreateObsolete_FixCompiles_OnOlderConsumers(string framework)
    {
        var references = Consumer(framework);
        return CodeFixTestRunner.RunAsync<Sha256CreateObsoleteAnalyzer, Sha256CreateObsoleteCodeFixProvider>(
            """
            using System;
            using System.Security.Cryptography;
            class C
            {
                byte[] M(byte[] data) => {|E128072:SHA256.Create()|}.ComputeHash(data);
            }
            """,
            """
            using System;
            using System.Security.Cryptography;
            class C
            {
                byte[] M(byte[] data) => SHA256.HashData(data);
            }
            """,
            references);
    }

    private static ReferenceAssemblies Consumer(string framework)
    {
        return string.Equals(framework, "net8.0", System.StringComparison.Ordinal)
            ? TestReferences.Net80Consumer
            : TestReferences.Net90Consumer;
    }
}
