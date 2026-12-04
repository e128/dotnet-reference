using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class LazyFieldThreadSafetyCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<LazyFieldThreadSafetyAnalyzer, LazyFieldThreadSafetyCodeFixProvider>(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RemovesTheNoneMode()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Threading;

            class C
            {
                private readonly Lazy<int> {|E128194:value = new Lazy<int>(() => 1, LazyThreadSafetyMode.None)|};
            }
            """,
            """
            using System;
            using System.Threading;

            class C
            {
                private readonly Lazy<int> value = new Lazy<int>(() => 1);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RemovesTheFalseThreadSafetyFlag()
    {
        return VerifyFixAsync(
            """
            using System;

            class C
            {
                private readonly Lazy<int> {|E128194:value = new Lazy<int>(() => 1, isThreadSafe: false)|};
            }
            """,
            """
            using System;

            class C
            {
                private readonly Lazy<int> value = new Lazy<int>(() => 1);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_LeavesTheParameterlessConstruction()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Threading;

            class C
            {
                private readonly Lazy<int> {|E128194:value = new Lazy<int>(LazyThreadSafetyMode.None)|};
            }
            """,
            """
            using System;
            using System.Threading;

            class C
            {
                private readonly Lazy<int> value = new Lazy<int>();
            }
            """);
    }
}
