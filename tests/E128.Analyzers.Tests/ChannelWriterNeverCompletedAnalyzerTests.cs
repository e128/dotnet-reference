using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ChannelWriterNeverCompletedAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task WriteAsyncAndReadAllAsyncWithoutComplete_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelWriterNeverCompletedAnalyzer>("""
            using System.Threading.Channels;
            using System.Threading.Tasks;
            class C
            {
                async Task M()
                {
                    var {|E128466:channel|} = Channel.CreateUnbounded<int>();
                    await channel.Writer.WriteAsync(1);
                    await foreach (var item in channel.Reader.ReadAllAsync())
                    {
                        System.Console.WriteLine(item);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ProducerInLambdaWithoutComplete_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelWriterNeverCompletedAnalyzer>("""
            using System.Threading.Channels;
            using System.Threading.Tasks;
            class C
            {
                async Task M()
                {
                    var {|E128466:channel|} = Channel.CreateBounded<int>(4);
                    _ = Task.Run(() => channel.Writer.TryWrite(1));
                    while (await channel.Reader.WaitToReadAsync())
                    {
                        channel.Reader.TryRead(out _);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CompleteCalled_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelWriterNeverCompletedAnalyzer>("""
            using System.Threading.Channels;
            using System.Threading.Tasks;
            class C
            {
                async Task M()
                {
                    var channel = Channel.CreateUnbounded<int>();
                    await channel.Writer.WriteAsync(1);
                    channel.Writer.Complete();
                    await foreach (var item in channel.Reader.ReadAllAsync())
                    {
                        System.Console.WriteLine(item);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TryCompleteInsideLambda_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelWriterNeverCompletedAnalyzer>("""
            using System.Threading.Channels;
            using System.Threading.Tasks;
            class C
            {
                async Task M()
                {
                    var channel = Channel.CreateUnbounded<int>();
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            await channel.Writer.WriteAsync(1);
                        }
                        finally
                        {
                            channel.Writer.TryComplete();
                        }
                    });
                    await foreach (var item in channel.Reader.ReadAllAsync())
                    {
                        System.Console.WriteLine(item);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ChannelReturned_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelWriterNeverCompletedAnalyzer>("""
            using System.Threading.Channels;
            using System.Threading.Tasks;
            class C
            {
                async Task<Channel<int>> M()
                {
                    var channel = Channel.CreateUnbounded<int>();
                    await channel.Writer.WriteAsync(1);
                    await foreach (var item in channel.Reader.ReadAllAsync())
                    {
                        System.Console.WriteLine(item);
                    }

                    return channel;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ChannelPassedToMethod_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelWriterNeverCompletedAnalyzer>("""
            using System.Threading.Channels;
            using System.Threading.Tasks;
            class C
            {
                static void Finish(Channel<int> channel)
                {
                    channel.Writer.Complete();
                }

                async Task M()
                {
                    var channel = Channel.CreateUnbounded<int>();
                    await channel.Writer.WriteAsync(1);
                    await foreach (var item in channel.Reader.ReadAllAsync())
                    {
                        System.Console.WriteLine(item);
                    }

                    Finish(channel);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task WriterCopiedToLocal_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelWriterNeverCompletedAnalyzer>("""
            using System.Threading.Channels;
            using System.Threading.Tasks;
            class C
            {
                async Task M()
                {
                    var channel = Channel.CreateUnbounded<int>();
                    var writer = channel.Writer;
                    await writer.WriteAsync(1);
                    writer.Complete();
                    await foreach (var item in channel.Reader.ReadAllAsync())
                    {
                        System.Console.WriteLine(item);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoConsumer_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelWriterNeverCompletedAnalyzer>("""
            using System.Threading.Channels;
            using System.Threading.Tasks;
            class C
            {
                async Task M()
                {
                    var channel = Channel.CreateUnbounded<int>();
                    await channel.Writer.WriteAsync(1);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoProducer_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelWriterNeverCompletedAnalyzer>("""
            using System.Threading.Channels;
            using System.Threading.Tasks;
            class C
            {
                async Task M()
                {
                    var channel = Channel.CreateUnbounded<int>();
                    await foreach (var item in channel.Reader.ReadAllAsync())
                    {
                        System.Console.WriteLine(item);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task LocalFromOtherFactory_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelWriterNeverCompletedAnalyzer>("""
            using System.Threading.Channels;
            using System.Threading.Tasks;
            class Factory
            {
                public static Channel<int> CreateUnbounded<T>() => Channel.CreateUnbounded<int>();
            }

            class C
            {
                async Task M()
                {
                    var channel = Factory.CreateUnbounded<int>();
                    await channel.Writer.WriteAsync(1);
                    await foreach (var item in channel.Reader.ReadAllAsync())
                    {
                        System.Console.WriteLine(item);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SingleReadAndEarlyExit_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelWriterNeverCompletedAnalyzer>("""
            using System.Threading;
            using System.Threading.Channels;
            using System.Threading.Tasks;
            class C
            {
                async Task<int> ReadOne()
                {
                    var channel = Channel.CreateUnbounded<int>();
                    await channel.Writer.WriteAsync(1);
                    return await channel.Reader.ReadAsync();
                }

                async Task BreakAfterOne()
                {
                    var channel = Channel.CreateUnbounded<int>();
                    await channel.Writer.WriteAsync(1);
                    await foreach (var item in channel.Reader.ReadAllAsync())
                    {
                        System.Console.WriteLine(item);
                        break;
                    }
                }

                async Task WithCancellation(CancellationToken token)
                {
                    var channel = Channel.CreateUnbounded<int>();
                    await channel.Writer.WriteAsync(1);
                    await foreach (var item in channel.Reader.ReadAllAsync(token))
                    {
                        System.Console.WriteLine(item);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task OtherLocalInitializer_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ChannelWriterNeverCompletedAnalyzer>("""
            using System.Collections.Generic;
            class C
            {
                void M()
                {
                    var list = new List<int>();
                    list.Add(1);
                }
            }
            """);
    }
}
