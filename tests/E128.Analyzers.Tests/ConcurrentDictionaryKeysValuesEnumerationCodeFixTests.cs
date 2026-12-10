using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ConcurrentDictionaryKeysValuesEnumerationCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<
            ConcurrentDictionaryKeysValuesEnumerationAnalyzer,
            ConcurrentDictionaryKeysValuesEnumerationCodeFixProvider>(
            source,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_DeconstructsTheKeyLoop()
    {
        return VerifyFixAsync(
            """
            using System.Collections.Concurrent;

            class C
            {
                void M(ConcurrentDictionary<string, int> map)
                {
                    foreach (var key in {|E128331:map.Keys|})
                    {
                        _ = key;
                    }
                }
            }
            """,
            """
            using System.Collections.Concurrent;

            class C
            {
                void M(ConcurrentDictionary<string, int> map)
                {
                    foreach (var (key, _) in map)
                    {
                        _ = key;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheLoopDeclaresAnExplicitElementType()
    {
        return CodeFixTestRunner.NoFixAsync<
            ConcurrentDictionaryKeysValuesEnumerationAnalyzer,
            ConcurrentDictionaryKeysValuesEnumerationCodeFixProvider>(
            """
            using System.Collections.Concurrent;

            class C
            {
                void M(ConcurrentDictionary<string, int> map)
                {
                    foreach (string key in {|E128331:map.Keys|})
                    {
                        _ = key;
                    }
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_DeconstructsTheValueLoop()
    {
        return VerifyFixAsync(
            """
            using System.Collections.Concurrent;

            class C
            {
                void M(ConcurrentDictionary<string, int> map)
                {
                    foreach (var value in {|E128331:map.Values|})
                    {
                        _ = value;
                    }
                }
            }
            """,
            """
            using System.Collections.Concurrent;

            class C
            {
                void M(ConcurrentDictionary<string, int> map)
                {
                    foreach (var (_, value) in map)
                    {
                        _ = value;
                    }
                }
            }
            """);
    }
}
