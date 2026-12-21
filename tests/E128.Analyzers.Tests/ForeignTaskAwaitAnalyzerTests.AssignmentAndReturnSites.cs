using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed partial class ForeignTaskAwaitAnalyzerTests
{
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

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForReturnSitesTheRuleDoesNotOwn()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System.Threading.Tasks;

            class C
            {
                private const Task Nothing = null;
                private Task _task = Task.Delay(1);

                public C() => _ = _task;

                dynamic Untyped() => _task;

                Task Constant() => Nothing;

                Task Qualified() => C.Nothing;

                static TaskCompletionSource<int> Create() => new();

                async Task FromInvocation()
                {
                    await Create().Task;
                }
            }
            """ + Stubs);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAMemberLacksTheCompletedTaskExemption()
    {
        return AnalyzerTestRunner.VerifyAsync<ForeignTaskAwaitAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            namespace Lookalike
            {
                [AttributeUsage(AttributeTargets.All)]
                sealed class CompletedTaskAttribute : Attribute { }

                class C
                {
                    [CompletedTask]
                    private Task _marked = Task.Delay(1);

                    [NonSerialized]
                    private Task _other = Task.Delay(1);

                    private readonly Task _assigned;

                    public C(Task task)
                    {
                        _assigned = task;
                    }

                    Task Marked() => {|E128303:_marked|};

                    Task Other() => {|E128303:_other|};

                    Task Assigned() => {|E128303:_assigned|};
                }
            }
            """ + Stubs);
    }
}
