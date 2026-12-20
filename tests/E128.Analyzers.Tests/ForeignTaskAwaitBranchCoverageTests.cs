using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ForeignTaskAwaitBranchCoverageTests
{
    private const string Stubs = UnawaitedSwitchToMainThreadAnalyzerTests.Stubs;

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenReceiverOrMemberIsAssignedBeforeAwait()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class C
            {
                private Task task;

                async Task FromMember()
                {
                    this.task = Task.Delay(1);
                    await this.task;
                }

                async Task FromReceiver(TaskCompletionSource<int> source)
                {
                    source = new TaskCompletionSource<int>();
                    await source.Task;
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenIndexerReturnsForeignField()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class C
            {
                private Task task;

                public Task this[int index] => {|E128303:task|};
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenReceiverIsWrittenOnlyAfterTheAwait()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class C
            {
                async Task M(TaskCompletionSource<int> source)
                {
                    await {|E128303:source.Task|};
                    source = new TaskCompletionSource<int>();
                }
            }
            """ + Stubs);
    }
}
