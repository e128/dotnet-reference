using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ValueTaskSourceWriteAfterCompletionAnalyzerTests
{
    private const string SourceHeader = """
        using System;
        using System.Threading.Tasks;
        using System.Threading.Tasks.Sources;

        """;

    private const string SourceMembers = """
        public int GetResult(short token) => _core.GetResult(token);

        public ValueTaskSourceStatus GetStatus(short token) => _core.GetStatus(token);

        public void OnCompleted(
            Action<object> continuation,
            object state,
            short token,
            ValueTaskSourceOnCompletedFlags flags)
        {
            _core.OnCompleted(continuation, state, token, flags);
        }
        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task FieldWrittenAfterSetResult_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<ValueTaskSourceWriteAfterCompletionAnalyzer>(SourceHeader + $$"""
            sealed class Source : IValueTaskSource<int>
            {
                private ManualResetValueTaskSourceCore<int> _core;
                private bool _inUse;

                {{SourceMembers}}

                public void Complete(int value)
                {
                    _core.SetResult(value);
                    {|E128468:_inUse|} = false;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FieldIncrementedAfterSetException_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<ValueTaskSourceWriteAfterCompletionAnalyzer>(SourceHeader + $$"""
            sealed class Source : IValueTaskSource<int>
            {
                private ManualResetValueTaskSourceCore<int> _core;
                private int _completions;

                {{SourceMembers}}

                public void Fail(Exception error)
                {
                    _core.SetException(error);
                    {|E128468:_completions|}++;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CompoundAssignmentThroughThis_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<ValueTaskSourceWriteAfterCompletionAnalyzer>(SourceHeader + $$"""
            sealed class Source : IValueTaskSource<int>
            {
                private ManualResetValueTaskSourceCore<int> _core;
                private int _total;

                {{SourceMembers}}

                public void Complete(int value)
                {
                    this._core.SetResult(value);
                    {|E128468:this._total|} += value;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CompletionAndWriteOnDifferentInstances_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ValueTaskSourceWriteAfterCompletionAnalyzer>(SourceHeader + """
            sealed class Source
            {
                private ManualResetValueTaskSourceCore<int> _core;
                private bool _inUse;

                public void Complete(Source other)
                {
                    _core.SetResult(1);
                    other._inUse = false;
                }

                public void CompleteOther(Source other)
                {
                    other._core.SetResult(1);
                    _inUse = false;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FieldWrittenBeforeSetResult_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ValueTaskSourceWriteAfterCompletionAnalyzer>(SourceHeader + $$"""
            sealed class Source : IValueTaskSource<int>
            {
                private ManualResetValueTaskSourceCore<int> _core;
                private bool _inUse;

                {{SourceMembers}}

                public void Complete(int value)
                {
                    _inUse = false;
                    _core.SetResult(value);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StaticFieldWrittenAfterSetResult_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ValueTaskSourceWriteAfterCompletionAnalyzer>(SourceHeader + $$"""
            sealed class Source : IValueTaskSource<int>
            {
                private static int s_completed;
                private ManualResetValueTaskSourceCore<int> _core;

                {{SourceMembers}}

                public void Complete(int value)
                {
                    _core.SetResult(value);
                    s_completed++;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task LocalWrittenAfterSetResult_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ValueTaskSourceWriteAfterCompletionAnalyzer>(SourceHeader + $$"""
            sealed class Source : IValueTaskSource<int>
            {
                private ManualResetValueTaskSourceCore<int> _core;

                {{SourceMembers}}

                public void Complete(int value)
                {
                    var done = false;
                    _core.SetResult(value);
                    done = true;
                    Console.WriteLine(done);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CoreResetAfterSetResult_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ValueTaskSourceWriteAfterCompletionAnalyzer>(SourceHeader + $$"""
            sealed class Source : IValueTaskSource<int>
            {
                private ManualResetValueTaskSourceCore<int> _core;

                {{SourceMembers}}

                public void Complete(int value)
                {
                    _core.SetResult(value);
                    _core.Reset();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task WriteInsideNestedLambdaAfterSetResult_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ValueTaskSourceWriteAfterCompletionAnalyzer>(SourceHeader + $$"""
            sealed class Source : IValueTaskSource<int>
            {
                private ManualResetValueTaskSourceCore<int> _core;
                private bool _inUse;

                {{SourceMembers}}

                public Action Complete(int value)
                {
                    _core.SetResult(value);
                    return () => _inUse = false;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CoreReceiverIsLocal_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ValueTaskSourceWriteAfterCompletionAnalyzer>(SourceHeader + $$"""
            sealed class Source : IValueTaskSource<int>
            {
                private ManualResetValueTaskSourceCore<int> _core;
                private bool _inUse;

                {{SourceMembers}}

                public void Complete(int value)
                {
                    var local = new ManualResetValueTaskSourceCore<int>();
                    local.SetResult(value);
                    _inUse = false;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task OtherSetResultOwner_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ValueTaskSourceWriteAfterCompletionAnalyzer>("""
            using System.Threading.Tasks;
            sealed class Owner
            {
                private readonly TaskCompletionSource<int> _tcs = new();
                private bool _inUse;

                public void Complete(int value)
                {
                    _tcs.SetResult(value);
                    _inUse = false;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SetResultWithoutLaterStatements_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ValueTaskSourceWriteAfterCompletionAnalyzer>(SourceHeader + $$"""
            sealed class Source : IValueTaskSource<int>
            {
                private ManualResetValueTaskSourceCore<int> _core;

                {{SourceMembers}}

                public void Complete(int value)
                {
                    _core.SetResult(value);
                }
            }
            """);
    }
}
