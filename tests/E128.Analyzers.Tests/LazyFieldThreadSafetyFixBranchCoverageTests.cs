using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class LazyFieldThreadSafetyFixBranchCoverageTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Fixes_ConstantModeAndReorderedNamedArguments()
    {
        return CodeFixTestRunner.RunAsync<LazyFieldThreadSafetyAnalyzer, LazyFieldThreadSafetyCodeFixProvider>(
            """
            using System;
            using System.Threading;

            class C
            {
                private readonly Lazy<int> {|E128194:first = new Lazy<int>(() => 1, (LazyThreadSafetyMode)0)|};
                private readonly Lazy<int> {|E128194:second = new Lazy<int>(mode: LazyThreadSafetyMode.None, valueFactory: () => 2)|};

                public int Sum() => first.Value + second.Value;
            }
            """,
            """
            using System;
            using System.Threading;

            class C
            {
                private readonly Lazy<int> first = new Lazy<int>(() => 1);
                private readonly Lazy<int> second = new Lazy<int>(valueFactory: () => 2);

                public int Sum() => first.Value + second.Value;
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fixes_DefaultModeInTargetTypedConstruction()
    {
        return CodeFixTestRunner.RunAsync<LazyFieldThreadSafetyAnalyzer, LazyFieldThreadSafetyCodeFixProvider>(
            """
            using System;
            using System.Threading;

            class C
            {
                private readonly Lazy<int> {|E128194:value = new(() => 1, default(LazyThreadSafetyMode))|};

                public int Value => value.Value;
            }
            """,
            """
            using System;
            using System.Threading;

            class C
            {
                private readonly Lazy<int> value = new(() => 1);

                public int Value => value.Value;
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }
}
