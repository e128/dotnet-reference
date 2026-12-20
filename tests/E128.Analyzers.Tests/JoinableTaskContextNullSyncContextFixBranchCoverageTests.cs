using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class JoinableTaskContextNullSyncContextFixBranchCoverageTests
{
    private const string Stub = """
        namespace Microsoft.VisualStudio.Threading
        {
            internal class JoinableTaskContext
            {
                public JoinableTaskContext(
                    System.Threading.Thread? mainThread = null,
                    System.Threading.SynchronizationContext? synchronizationContext = null)
                {
                }

                public static JoinableTaskContext CreateNoOpContext() => new();
            }
        }
        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task UsesNoOpFactory_WhenThreadIsOmittedAndContextIsExplicitNull()
    {
        return CodeFixTestRunner.RunAsync<JoinableTaskContextNullSyncContextAnalyzer, JoinableTaskContextNullSyncContextCodeFixProvider>(
            """
            #nullable enable
            using Microsoft.VisualStudio.Threading;

            class C
            {
                JoinableTaskContext Create() => new JoinableTaskContext(synchronizationContext: {|E128322:null|});
            }
            """ + "\n\n" + Stub,
            """
            #nullable enable
            using Microsoft.VisualStudio.Threading;

            class C
            {
                JoinableTaskContext Create() => JoinableTaskContext.CreateNoOpContext();
            }
            """ + "\n\n" + Stub,
            options: CodeFixTestRunner.StrictWarnings with
            {
                CodeActionEquivalenceKey = JoinableTaskContextNullSyncContextCodeFixProvider.NoOpContextEquivalenceKey
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DeclinesNoOpFactory_WhenConstructorHasNoThreadParameter()
    {
        return CodeFixTestRunner.NoFixAsync<JoinableTaskContextNullSyncContextAnalyzer, JoinableTaskContextNullSyncContextCodeFixProvider>(
            """
            #nullable enable
            using System.Threading;
            using Microsoft.VisualStudio.Threading;

            class C
            {
                JoinableTaskContext Create() => {|E128322:new JoinableTaskContext(1)|};
            }

            namespace Microsoft.VisualStudio.Threading
            {
                internal class JoinableTaskContext
                {
                    public JoinableTaskContext(int value, SynchronizationContext? synchronizationContext = null)
                    {
                    }

                    public static JoinableTaskContext CreateNoOpContext() => new(1, SynchronizationContext.Current);
                }
            }
            """,
            CodeFixTestRunner.StrictWarnings with
            {
                CodeActionEquivalenceKey = JoinableTaskContextNullSyncContextCodeFixProvider.NoOpContextEquivalenceKey
            });
    }
}
