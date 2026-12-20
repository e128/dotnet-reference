using System;
using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ParallelForEachAsyncCapShapeTests
{
    private const string Header = "using System.Collections.Generic;\nusing System.Threading;\nusing System.Threading.Tasks;\n\n";

    private const string DeepChain = """
        class C
        {
            Task M(List<int> items)
            {
                var o1 = new ParallelOptions();
                var o2 = o1;
                var o3 = o2;
                var o4 = o3;
                var o5 = o4;
                var o6 = o5;
                return Parallel.ForEachAsync(items, o6, (item, ct) => default);
            }
        }
        """;

    private const string ConditionalOptions = """
        class C
        {
            Task M(List<int> items, bool flag)
            {
                return Parallel.ForEachAsync(
                    items,
                    flag ? new ParallelOptions() : new ParallelOptions(),
                    (item, ct) => default);
            }
        }
        """;

    private const string UnresolvableFactories = """
        class C
        {
            Task Multi(List<int> items)
            {
                return Parallel.ForEachAsync(items, CreateMulti(), (item, ct) => default);
            }

            Task Throwing(List<int> items)
            {
                return Parallel.ForEachAsync(items, CreateThrowing(), (item, ct) => default);
            }

            static ParallelOptions CreateMulti()
            {
                var options = new ParallelOptions();
                return options;
            }

            static ParallelOptions CreateThrowing()
            {
                throw new System.InvalidOperationException();
            }
        }
        """;

    private const string BlockFactory = """
        class C
        {
            Task M(List<int> items)
            {
                return {|E128187:Parallel.ForEachAsync(items, Create(), (item, ct) => default)|};
            }

            static ParallelOptions Create()
            {
                return new ParallelOptions();
            }
        }
        """;

    private const string UnrelatedAssignments = """
        class C
        {
            Task M(List<int> items, int count)
            {
                count = 1;
                var other = new ParallelOptions();
                other.MaxDegreeOfParallelism = 4;
                var options = new ParallelOptions();
                return {|E128187:Parallel.ForEachAsync(items, options, (item, ct) => default)|};
            }
        }
        """;

    private const string CapAfterCall = """
        class C
        {
            Task M(List<int> items)
            {
                var options = new ParallelOptions();
                var task = {|E128187:Parallel.ForEachAsync(items, options, (item, ct) => default)|};
                options.MaxDegreeOfParallelism = 4;
                return task;
            }
        }
        """;

    private static Task VerifyAsync(string classSource)
    {
        return AnalyzerTestRunner.VerifyAsync<ParallelForEachAsyncCapAnalyzer>(Header + classSource);
    }


    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheOptionsChainExceedsTheResolveDepth()
    {
        return VerifyAsync(DeepChain);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheOptionsArgumentIsAConditional()
    {
        return VerifyAsync(ConditionalOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheFactoryBodyIsNotASingleReturn()
    {
        return VerifyAsync(UnresolvableFactories);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fires_WhenTheFactoryIsABlockWithOneReturn()
    {
        return VerifyAsync(BlockFactory);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fires_WhenEarlierAssignmentsTargetOtherSymbols()
    {
        return VerifyAsync(UnrelatedAssignments);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fires_WhenTheCapComesAfterTheCall()
    {
        return VerifyAsync(CapAfterCall);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new ParallelForEachAsyncCapAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }
}
