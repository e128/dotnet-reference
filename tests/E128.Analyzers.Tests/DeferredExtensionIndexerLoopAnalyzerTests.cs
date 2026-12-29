using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DeferredExtensionIndexerLoopAnalyzerTests
{
    private static Task VerifyAsync(string code, DiagnosticResult[]? expected = null)
    {
        return AnalyzerTestRunner.VerifyAsync<DeferredExtensionIndexerLoopAnalyzer>(
            code,
            expected,
            new AnalyzerTestOptions
            {
                LanguageVersion = LanguageVersion.Preview,
                SuppressedDiagnosticIds = ["RSEXPERIMENTAL006"],
            });
    }

    private const string ExtensionsSource =
        """
        using System.Collections.Generic;
        using System.Linq;

        internal static class Extensions
        {
            extension(IEnumerable<int> source)
            {
                public int this[int index] => source.ElementAt(index);
            }
        }
        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnIndexedLoopReadsTheExtensionIndexer()
    {
        return VerifyAsync(
            ExtensionsSource + """

            internal static class Reader
            {
                internal static int Sum(IEnumerable<int> values)
                {
                    var sum = 0;
                    for (var i = 0; i < 10; i++)
                    {
                        sum += {|E128434:values[i]|};
                    }

                    return sum;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheReceiverIsAnOrderedEnumerable()
    {
        return VerifyAsync(
            ExtensionsSource + """

            internal static class Reader
            {
                internal static int Sum(IEnumerable<int> values, int count)
                {
                    var ordered = values.OrderBy(static value => value);
                    var sum = 0;
                    for (var i = 0; i < count; i++)
                    {
                        sum += {|E128434:ordered[i]|};
                    }

                    return sum;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheExtensionIndexerIsNotOnAnEnumerable()
    {
        return VerifyAsync(
            """
            internal sealed class Pair(int first, int second)
            {
                internal int First => first;
                internal int Second => second;
            }

            internal static class Extensions
            {
                extension(Pair pair)
                {
                    public int this[int index] => index == 0 ? pair.First : pair.Second;
                }
            }

            internal static class Reader
            {
                internal static int Sum(Pair values)
                {
                    var sum = 0;
                    for (var i = 0; i < 2; i++)
                    {
                        sum += values[i];
                    }

                    return sum;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLoopUsesAConstantIndex()
    {
        return VerifyAsync(
            ExtensionsSource + """

            internal static class Reader
            {
                internal static int Sum(IEnumerable<int> values)
                {
                    var sum = 0;
                    for (var i = 0; i < 10; i++)
                    {
                        sum += values[0];
                    }

                    return sum;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReadIsOutsideALoop()
    {
        return VerifyAsync(
            ExtensionsSource + """

            internal static class Reader
            {
                internal static int First(IEnumerable<int> values)
                {
                    return values[0];
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReceiverHasAnInstanceIndexer()
    {
        return VerifyAsync(
            ExtensionsSource + """

            internal static class Reader
            {
                internal static int Sum(List<int> values)
                {
                    var sum = 0;
                    for (var i = 0; i < values.Count; i++)
                    {
                        sum += values[i];
                    }

                    return sum;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReadIsInsideALambda()
    {
        return VerifyAsync(
            ExtensionsSource + """

            internal static class Reader
            {
                internal static int Sum(IEnumerable<int> values)
                {
                    var sum = 0;
                    for (var i = 0; i < 10; i++)
                    {
                        System.Action action = () => sum += values[i];
                        action();
                    }

                    return sum;
                }
            }
            """);
    }
}
