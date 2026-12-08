using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class JoinableTaskContextNullSyncContextAnalyzerTests
{
    private const string JoinableTaskContextStub = """
        namespace Microsoft.VisualStudio.Threading
        {
            public class JoinableTaskContext
            {
                public JoinableTaskContext(
                    System.Threading.Thread mainThread = null,
                    System.Threading.SynchronizationContext synchronizationContext = null)
                {
                }

                public static JoinableTaskContext CreateNoOpContext() => null;
            }
        }
        """;

    private const string Preamble = """
        using System.Threading;
        using Microsoft.VisualStudio.Threading;
        """;

    private static Task VerifyAsync(string body)
    {
        return AnalyzerTestRunner.VerifyAsync<JoinableTaskContextNullSyncContextAnalyzer>(
            Preamble + "\n\n" + body,
            options: new AnalyzerTestOptions { Sources = [JoinableTaskContextStub] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSynchronizationContextIsOmittedAfterANullThread()
    {
        return VerifyAsync("""
            class Test
            {
                void Create() => {|E128322:new JoinableTaskContext(null)|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSynchronizationContextIsOmittedAfterAThread()
    {
        return VerifyAsync("""
            class Test
            {
                void Create(Thread thread) => {|E128322:new JoinableTaskContext(thread)|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSynchronizationContextIsExplicitNull()
    {
        return VerifyAsync("""
            class Test
            {
                void Create1() => new JoinableTaskContext(null, {|E128322:null|});

                void Create2() => new JoinableTaskContext(Thread.CurrentThread, {|E128322:null|});
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSynchronizationContextIsDefault()
    {
        return VerifyAsync("""
            class Test
            {
                void Create() => new JoinableTaskContext(null, {|E128322:default(SynchronizationContext)|});
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSynchronizationContextIsANamedNullArgument()
    {
        return VerifyAsync("""
            class Test
            {
                void Create() => new JoinableTaskContext(synchronizationContext: {|E128322:null|});
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenCreationUsesTheTargetTypedForm()
    {
        return VerifyAsync("""
            class Test
            {
                JoinableTaskContext Create() => {|E128322:new(null)|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSynchronizationContextIsPassed()
    {
        return VerifyAsync("""
            class Test
            {
                void Create1() => new JoinableTaskContext(null, SynchronizationContext.Current);

                void Create2(Thread thread, SynchronizationContext context) => new JoinableTaskContext(thread, context);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNoArgumentIsPassed()
    {
        return VerifyAsync("""
            class Test
            {
                void Create() => new JoinableTaskContext();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheFactoryMethodCreatesTheContext()
    {
        return VerifyAsync("""
            class Test
            {
                void Create() => JoinableTaskContext.CreateNoOpContext();
            }
            """);
    }
}
