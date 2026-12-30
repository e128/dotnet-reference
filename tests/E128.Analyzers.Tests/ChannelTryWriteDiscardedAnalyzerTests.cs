using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ChannelTryWriteDiscardedAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task LocalBoundedChannel_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelTryWriteDiscardedAnalyzer>("""
            using System.Threading.Channels;
            class C
            {
                void M()
                {
                    var channel = Channel.CreateBounded<int>(1);
                    {|E128465:channel.Writer.TryWrite(1)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FieldInitializedWithOptions_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelTryWriteDiscardedAnalyzer>("""
            using System.Threading.Channels;
            class C
            {
                private readonly Channel<int> _channel = Channel.CreateBounded<int>(new BoundedChannelOptions(4));

                void M()
                {
                    {|E128465:_channel.Writer.TryWrite(1)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task WriterLocalFromBoundedChannel_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelTryWriteDiscardedAnalyzer>("""
            using System.Threading.Channels;
            class C
            {
                void M()
                {
                    var writer = Channel.CreateBounded<int>(1).Writer;
                    {|E128465:writer.TryWrite(1)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FieldAssignedInConstructor_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelTryWriteDiscardedAnalyzer>("""
            using System.Threading.Channels;
            class C
            {
                private readonly Channel<int> _channel;

                C()
                {
                    _channel = Channel.CreateBounded<int>(8);
                }

                void M()
                {
                    {|E128465:this._channel.Writer.TryWrite(1)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PropertyInitializedBounded_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelTryWriteDiscardedAnalyzer>("""
            using System.Threading.Channels;
            class C
            {
                private Channel<int> Queue { get; } = Channel.CreateBounded<int>(8);

                void M()
                {
                    {|E128465:Queue.Writer.TryWrite(1)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ResultTested_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelTryWriteDiscardedAnalyzer>("""
            using System.Threading.Channels;
            class C
            {
                bool M()
                {
                    var channel = Channel.CreateBounded<int>(1);
                    if (!channel.Writer.TryWrite(1))
                    {
                        return false;
                    }

                    return true;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ExplicitDiscard_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelTryWriteDiscardedAnalyzer>("""
            using System.Threading.Channels;
            class C
            {
                void M()
                {
                    var channel = Channel.CreateBounded<int>(1);
                    _ = channel.Writer.TryWrite(1);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TopLevelChannelReassignedToUnbounded_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelTryWriteDiscardedAnalyzer>("""
            using System.Threading.Channels;
            var channel = Channel.CreateBounded<int>(1);
            channel = Channel.CreateUnbounded<int>();
            channel.Writer.TryWrite(1);
            """, options: new AnalyzerTestOptions { OutputKind = OutputKind.ConsoleApplication });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UnboundedChannel_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelTryWriteDiscardedAnalyzer>("""
            using System.Threading.Channels;
            class C
            {
                void M()
                {
                    var channel = Channel.CreateUnbounded<int>();
                    channel.Writer.TryWrite(1);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DropWriteMode_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelTryWriteDiscardedAnalyzer>("""
            using System.Threading.Channels;
            class C
            {
                void M()
                {
                    var channel = Channel.CreateBounded<int>(
                        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
                    channel.Writer.TryWrite(1);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task OptionsVariable_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelTryWriteDiscardedAnalyzer>("""
            using System.Threading.Channels;
            class C
            {
                void M(BoundedChannelOptions options)
                {
                    var channel = Channel.CreateBounded<int>(options);
                    channel.Writer.TryWrite(1);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ItemDroppedCallback_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelTryWriteDiscardedAnalyzer>("""
            using System.Threading.Channels;
            class C
            {
                void M()
                {
                    var channel = Channel.CreateBounded<int>(new BoundedChannelOptions(1), item => { });
                    channel.Writer.TryWrite(1);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task WriterParameter_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelTryWriteDiscardedAnalyzer>("""
            using System.Threading.Channels;
            class C
            {
                void M(ChannelWriter<int> writer)
                {
                    writer.TryWrite(1);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FieldWithoutCreationEvidence_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelTryWriteDiscardedAnalyzer>("""
            using System.Threading.Channels;
            class C
            {
                private Channel<int> _channel;

                void M()
                {
                    _channel.Writer.TryWrite(1);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task FieldWithMixedCreations_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelTryWriteDiscardedAnalyzer>("""
            using System.Threading.Channels;
            class C
            {
                private Channel<int> _channel = Channel.CreateBounded<int>(1);

                void Reset()
                {
                    _channel = Channel.CreateUnbounded<int>();
                }

                void M()
                {
                    _channel.Writer.TryWrite(1);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NonChannelFactory_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelTryWriteDiscardedAnalyzer>("""
            using System.Threading.Channels;
            class Factory
            {
                public static Channel<int> CreateBounded<T>(int capacity) => Channel.CreateUnbounded<int>();
            }

            class C
            {
                void M()
                {
                    var channel = Factory.CreateBounded<int>(1);
                    channel.Writer.TryWrite(1);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CustomTryWrite_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelTryWriteDiscardedAnalyzer>("""
            class Sink
            {
                public bool TryWrite(int value) => true;
            }

            class C
            {
                void M()
                {
                    var sink = new Sink();
                    sink.TryWrite(1);
                }
            }
            """);
    }
}
