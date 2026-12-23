using System;
using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraLazyOfTaskTests
{
    private const string ThreadingStubs = """
        namespace Microsoft.VisualStudio.Threading
        {
            public sealed class AsyncLazy<T>
            {
                public AsyncLazy(System.Func<System.Threading.Tasks.Task<T>> valueFactory) { }
            }

            public class JoinableTaskFactory
            {
                public void Run(System.Func<System.Threading.Tasks.Task> asyncMethod) { }
            }
        }

        """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<LazyOfTaskInsteadOfAsyncLazyAnalyzer>(
            code,
            options: new AnalyzerTestOptions { Sources = [ThreadingStubs] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_Throws_WhenContextIsNull()
    {
        var analyzer = new LazyOfTaskInsteadOfAsyncLazyAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCreationIsNotAGenericLazy()
    {
        return VerifyAsync("""
            using System;
            using System.Collections.Generic;

            class Test
            {
                object value = new object();
                List<int> numbers = new List<int>();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLazyCreationHasNoArgumentList()
    {
        return VerifyAsync("""
            using System;

            class Test
            {
                Lazy<int> value = new Lazy<int> { };
            }
            """);
    }

}
