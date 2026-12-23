using System;
using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraJoinableTaskContextTests
{
    private const string Stub = """
                                namespace Microsoft.VisualStudio.Threading
                                {
                                    public class JoinableTaskContext
                                    {
                                        public JoinableTaskContext(
                                            System.Threading.Thread mainThread = null,
                                            System.Threading.SynchronizationContext synchronizationContext = null)
                                        {
                                        }

                                        public JoinableTaskContext(int marker)
                                        {
                                        }

                                        public static JoinableTaskContext CreateNoOpContext() => null;
                                    }

                                    public class DerivedJoinableTaskContext : JoinableTaskContext
                                    {
                                        public DerivedJoinableTaskContext(
                                            System.Threading.SynchronizationContext synchronizationContext = null)
                                            : base(null, synchronizationContext)
                                        {
                                        }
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
            options: new AnalyzerTestOptions { Sources = [Stub] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_Throws_WhenContextIsNull()
    {
        var analyzer = new JoinableTaskContextNullSyncContextAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCreationUsesADerivedType()
    {
        return VerifyAsync("""
                           class Test
                           {
                               void Create() => _ = new DerivedJoinableTaskContext(null);
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenConstructorHasNoSynchronizationContextParameter()
    {
        return VerifyAsync("""
                           class Test
                           {
                               void Create() => _ = new JoinableTaskContext(1);
                           }
                           """);
    }
}
