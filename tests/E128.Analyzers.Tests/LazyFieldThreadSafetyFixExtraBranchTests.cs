using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class LazyFieldThreadSafetyFixExtraBranchTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_RemovesTheOnlyBooleanArgument()
    {
        return CodeFixTestRunner.RunAsync<LazyFieldThreadSafetyAnalyzer, LazyFieldThreadSafetyCodeFixProvider>(
            """
            using System;

            class C
            {
                private readonly Lazy<int> {|E128194:value = new(isThreadSafe: false)|};
                public int Value => value.Value;
            }
            """,
            """
            using System;

            class C
            {
                private readonly Lazy<int> value = new();
                public int Value => value.Value;
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_RemovesConstantBooleanAfterFactory()
    {
        return CodeFixTestRunner.RunAsync<LazyFieldThreadSafetyAnalyzer, LazyFieldThreadSafetyCodeFixProvider>(
            """
            using System;

            class C
            {
                public const bool Safe = false;
                private readonly Lazy<int> {|E128194:value = new(() => 42, Safe)|};
                public int Value => value.Value;
            }
            """,
            """
            using System;

            class C
            {
                public const bool Safe = false;
                private readonly Lazy<int> value = new(() => 42);
                public int Value => value.Value;
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }
}
