using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class JoinableTaskContextNullSyncContextCodeFixProviderTests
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

    private const string NullableJoinableTaskContextStub = """
        #nullable enable
        namespace Microsoft.VisualStudio.Threading
        {
            public class JoinableTaskContext
            {
                public JoinableTaskContext(
                    System.Threading.Thread? mainThread = null,
                    System.Threading.SynchronizationContext? synchronizationContext = null)
                {
                }

                public static JoinableTaskContext CreateNoOpContext() => new JoinableTaskContext();
            }
        }
        """;

    private const string Preamble = """
        using System.Threading;
        using Microsoft.VisualStudio.Threading;
        """;

    private static Task VerifyFixAsync(string body, string fixedBody, string equivalenceKey)
    {
        return CodeFixTestRunner.RunAsync<JoinableTaskContextNullSyncContextAnalyzer, JoinableTaskContextNullSyncContextCodeFixProvider>(
            Preamble + "\n\n" + body,
            Preamble + "\n\n" + fixedBody,
            options: new CodeFixTestOptions
            {
                Sources = [JoinableTaskContextStub],
                CodeActionEquivalenceKey = equivalenceKey
            });
    }

    private static Task VerifyNoFixAsync(string body, string equivalenceKey)
    {
        return CodeFixTestRunner.NoFixAsync<JoinableTaskContextNullSyncContextAnalyzer, JoinableTaskContextNullSyncContextCodeFixProvider>(
            Preamble + "\n\n" + body,
            new CodeFixTestOptions
            {
                Sources = [JoinableTaskContextStub],
                CodeActionEquivalenceKey = equivalenceKey
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PassesCurrentContext_WhenArgumentIsOmitted()
    {
        return VerifyFixAsync(
            """
            class Test
            {
                void Create1() => {|E128322:new JoinableTaskContext(null)|};

                void Create2() => {|E128322:new JoinableTaskContext(Thread.CurrentThread)|};
            }
            """,
            """
            class Test
            {
                void Create1() => new JoinableTaskContext(null, SynchronizationContext.Current);

                void Create2() => new JoinableTaskContext(Thread.CurrentThread, SynchronizationContext.Current);
            }
            """,
            JoinableTaskContextNullSyncContextCodeFixProvider.CurrentContextEquivalenceKey);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PassesCurrentContext_WhenArgumentIsExplicitNull()
    {
        return VerifyFixAsync(
            """
            class Test
            {
                void Create1() => new JoinableTaskContext(null, {|E128322:null|});

                void Create2() => new JoinableTaskContext(Thread.CurrentThread, {|E128322:null|});
            }
            """,
            """
            class Test
            {
                void Create1() => new JoinableTaskContext(null, SynchronizationContext.Current);

                void Create2() => new JoinableTaskContext(Thread.CurrentThread, SynchronizationContext.Current);
            }
            """,
            JoinableTaskContextNullSyncContextCodeFixProvider.CurrentContextEquivalenceKey);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NamesTheArgument_WhenAnotherArgumentIsNamed()
    {
        return VerifyFixAsync(
            """
            class Test
            {
                void Create() => {|E128322:new JoinableTaskContext(mainThread: null)|};
            }
            """,
            """
            class Test
            {
                void Create() => new JoinableTaskContext(mainThread: null, synchronizationContext: SynchronizationContext.Current);
            }
            """,
            JoinableTaskContextNullSyncContextCodeFixProvider.CurrentContextEquivalenceKey);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PassesCurrentContext_ForTheTargetTypedForm()
    {
        return VerifyFixAsync(
            """
            class Test
            {
                JoinableTaskContext Create() => {|E128322:new(null)|};
            }
            """,
            """
            class Test
            {
                JoinableTaskContext Create() => new(null, SynchronizationContext.Current);
            }
            """,
            JoinableTaskContextNullSyncContextCodeFixProvider.CurrentContextEquivalenceKey);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UsesTheNoOpFactory_WhenThreadIsNullOrOmitted()
    {
        return VerifyFixAsync(
            """
            class Test
            {
                void Create1() => {|E128322:new JoinableTaskContext(null)|};

                void Create2() => new JoinableTaskContext(null, {|E128322:null|});
            }
            """,
            """
            class Test
            {
                void Create1() => JoinableTaskContext.CreateNoOpContext();

                void Create2() => JoinableTaskContext.CreateNoOpContext();
            }
            """,
            JoinableTaskContextNullSyncContextCodeFixProvider.NoOpContextEquivalenceKey);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PassesCurrentContext_WithoutNullableAnnotation_WhenParameterIsAnnotated()
    {
        return CodeFixTestRunner.RunAsync<JoinableTaskContextNullSyncContextAnalyzer, JoinableTaskContextNullSyncContextCodeFixProvider>(
            Preamble + "\n\n" + """
            class Test
            {
                void Create1() => {|E128322:new JoinableTaskContext(null)|};
            }
            """,
            Preamble + "\n\n" + """
            class Test
            {
                void Create1() => new JoinableTaskContext(null, SynchronizationContext.Current);
            }
            """,
            options: new CodeFixTestOptions
            {
                Sources = [NullableJoinableTaskContextStub],
                CodeActionEquivalenceKey = JoinableTaskContextNullSyncContextCodeFixProvider.CurrentContextEquivalenceKey
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFactoryFix_WhenAThreadIsPassed()
    {
        return VerifyNoFixAsync(
            """
            class Test
            {
                void Create1(Thread thread) => {|E128322:new JoinableTaskContext(thread)|};

                void Create2(Thread thread) => new JoinableTaskContext(thread, {|E128322:null|});
            }
            """,
            JoinableTaskContextNullSyncContextCodeFixProvider.NoOpContextEquivalenceKey);
    }
}
