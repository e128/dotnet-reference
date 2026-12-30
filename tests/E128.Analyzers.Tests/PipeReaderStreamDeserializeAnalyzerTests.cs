using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class PipeReaderStreamDeserializeAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task GenericDeserializeAsync_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<PipeReaderStreamDeserializeAnalyzer>("""
                           using System.IO.Pipelines;
                           using System.Text.Json;
                           using System.Threading.Tasks;

                           class C
                           {
                               static ValueTask<int> M(PipeReader reader)
                               {
                                   return JsonSerializer.DeserializeAsync<int>({|E128461:reader.AsStream()|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TypeOverloadWithOptions_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<PipeReaderStreamDeserializeAnalyzer>("""
                           using System.IO.Pipelines;
                           using System.Text.Json;
                           using System.Threading.Tasks;

                           class C
                           {
                               static ValueTask<object?> M(PipeReader reader, JsonSerializerOptions options)
                               {
                                   return JsonSerializer.DeserializeAsync({|E128461:reader.AsStream(leaveOpen: true)|}, typeof(int), options);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DeserializeAsyncEnumerable_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<PipeReaderStreamDeserializeAnalyzer>("""
                           using System.Collections.Generic;
                           using System.IO.Pipelines;
                           using System.Text.Json;

                           class C
                           {
                               static IAsyncEnumerable<int> M(PipeReader reader)
                               {
                                   return JsonSerializer.DeserializeAsyncEnumerable<int>({|E128461:reader.AsStream()|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NamedStreamArgument_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<PipeReaderStreamDeserializeAnalyzer>("""
                           using System.IO.Pipelines;
                           using System.Text.Json;
                           using System.Threading;
                           using System.Threading.Tasks;

                           class C
                           {
                               static ValueTask<int> M(PipeReader reader, CancellationToken token)
                               {
                                   return JsonSerializer.DeserializeAsync<int>(cancellationToken: token, utf8Json: {|E128461:reader.AsStream()|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StreamHeldInLocal_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<PipeReaderStreamDeserializeAnalyzer>("""
                           using System.IO.Pipelines;
                           using System.Text.Json;
                           using System.Threading.Tasks;

                           class C
                           {
                               static async Task<int> M(PipeReader reader)
                               {
                                   await using var stream = reader.AsStream();
                                   return await JsonSerializer.DeserializeAsync<int>(stream);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PlainStream_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<PipeReaderStreamDeserializeAnalyzer>("""
                           using System.IO;
                           using System.Text.Json;
                           using System.Threading.Tasks;

                           class C
                           {
                               static ValueTask<int> M(Stream stream)
                               {
                                   return JsonSerializer.DeserializeAsync<int>(stream);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SynchronousDeserialize_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<PipeReaderStreamDeserializeAnalyzer>("""
                           using System.IO.Pipelines;
                           using System.Text.Json;

                           class C
                           {
                               static int M(PipeReader reader)
                               {
                                   return JsonSerializer.Deserialize<int>(reader.AsStream());
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UserSerializer_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<PipeReaderStreamDeserializeAnalyzer>("""
                           using System.IO;
                           using System.IO.Pipelines;
                           using System.Threading.Tasks;

                           static class Serializer
                           {
                               internal static ValueTask<T?> DeserializeAsync<T>(Stream stream)
                               {
                                   return default;
                               }

                               internal static ValueTask<T?> DeserializeAsync<T>(PipeReader reader)
                               {
                                   return default;
                               }
                           }

                           class C
                           {
                               static ValueTask<int> M(PipeReader reader)
                               {
                                   return Serializer.DeserializeAsync<int>(reader.AsStream());
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task OtherStreamMethodOnReader_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<PipeReaderStreamDeserializeAnalyzer>("""
                           using System.IO;
                           using System.IO.Pipelines;
                           using System.Text.Json;
                           using System.Threading.Tasks;

                           static class ReaderExtensions
                           {
                               internal static Stream ToStream(this PipeReader reader)
                               {
                                   return reader.AsStream();
                               }
                           }

                           class C
                           {
                               static ValueTask<int> M(PipeReader reader)
                               {
                                   return JsonSerializer.DeserializeAsync<int>(reader.ToStream());
                               }
                           }
                           """);
    }
}
