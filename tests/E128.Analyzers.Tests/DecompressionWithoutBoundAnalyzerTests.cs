using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DecompressionWithoutBoundAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheLoopHasNoBound()
    {
        return AnalyzerTestRunner.VerifyAsync<DecompressionWithoutBoundAnalyzer>("""
                           using System.IO;
                           using System.IO.Compression;

                           class C
                           {
                               void Run(Stream source)
                               {
                                   var memory = new MemoryStream();
                                   var buffer = new byte[1024];
                                   var gzip = new GZipStream(source, CompressionMode.Decompress);
                                   [|while (gzip.Read(buffer, 0, buffer.Length) > 0)
                                   {
                                       memory.Write(buffer, 0, buffer.Length);
                                   }|]
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLoopChecksTheOutputLength()
    {
        return AnalyzerTestRunner.VerifyAsync<DecompressionWithoutBoundAnalyzer>("""
                           using System.IO;
                           using System.IO.Compression;

                           class C
                           {
                               void Run(Stream source)
                               {
                                   var memory = new MemoryStream();
                                   var buffer = new byte[1024];
                                   var gzip = new GZipStream(source, CompressionMode.Decompress);
                                   while (gzip.Read(buffer, 0, buffer.Length) > 0)
                                   {
                                       if (memory.Length > 1_000_000)
                                       {
                                           break;
                                       }

                                       memory.Write(buffer, 0, buffer.Length);
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLoopDoesNotWriteMemory()
    {
        return AnalyzerTestRunner.VerifyAsync<DecompressionWithoutBoundAnalyzer>("""
                           using System.IO;
                           using System.IO.Compression;

                           class C
                           {
                               void Run(Stream source, Stream destination)
                               {
                                   var buffer = new byte[1024];
                                   var gzip = new GZipStream(source, CompressionMode.Decompress);
                                   while (gzip.Read(buffer, 0, buffer.Length) > 0)
                                   {
                                       destination.Write(buffer, 0, buffer.Length);
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReceiverIsAFileStream()
    {
        return AnalyzerTestRunner.VerifyAsync<DecompressionWithoutBoundAnalyzer>("""
                           using System.IO;
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task Run(string path)
                               {
                                   using var file = File.OpenRead(path);
                                   using var memory = new MemoryStream();
                                   var buffer = new byte[4096];
                                   int read;
                                   while ((read = await file.ReadAsync(buffer, 0, buffer.Length)) > 0)
                                   {
                                       memory.Write(buffer, 0, read);
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLoopComparesAMaxMember()
    {
        return AnalyzerTestRunner.VerifyAsync<DecompressionWithoutBoundAnalyzer>("""
                           using System.IO;
                           using System.IO.Compression;

                           class Options
                           {
                               public long MaxDecompressedBytes { get; set; }
                           }

                           class C
                           {
                               private readonly Options _options = new();

                               void Run(Stream source)
                               {
                                   var memory = new MemoryStream();
                                   var buffer = new byte[1024];
                                   var gzip = new GZipStream(source, CompressionMode.Decompress);
                                   long total = 0;
                                   int read;
                                   while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
                                   {
                                       total += read;
                                       if (total > _options.MaxDecompressedBytes)
                                       {
                                           break;
                                       }

                                       memory.Write(buffer, 0, read);
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLoopComparesTheTotalToANumericLiteral()
    {
        return AnalyzerTestRunner.VerifyAsync<DecompressionWithoutBoundAnalyzer>("""
                           using System.IO;
                           using System.IO.Compression;

                           class C
                           {
                               void Run(Stream source)
                               {
                                   var memory = new MemoryStream();
                                   var buffer = new byte[1024];
                                   var gzip = new GZipStream(source, CompressionMode.Decompress);
                                   long total = 0;
                                   int read;
                                   while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
                                   {
                                       total += read;
                                       if (total > 10_000_000)
                                       {
                                           break;
                                       }

                                       memory.Write(buffer, 0, read);
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLoopCallsThrowIfGreaterThan()
    {
        return AnalyzerTestRunner.VerifyAsync<DecompressionWithoutBoundAnalyzer>("""
                           using System;
                           using System.IO;
                           using System.IO.Compression;

                           class C
                           {
                               void Run(Stream source, long max)
                               {
                                   var memory = new MemoryStream();
                                   var buffer = new byte[1024];
                                   var gzip = new GZipStream(source, CompressionMode.Decompress);
                                   long total = 0;
                                   int read;
                                   while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
                                   {
                                       total += read;
                                       ArgumentOutOfRangeException.ThrowIfGreaterThan(total, max);
                                       memory.Write(buffer, 0, read);
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheStreamIsAZLibStream()
    {
        return AnalyzerTestRunner.VerifyAsync<DecompressionWithoutBoundAnalyzer>("""
                           using System.IO;
                           using System.IO.Compression;

                           class C
                           {
                               void Run(Stream source)
                               {
                                   var memory = new MemoryStream();
                                   var buffer = new byte[1024];
                                   var zlib = new ZLibStream(source, CompressionMode.Decompress);
                                   [|while (zlib.Read(buffer, 0, buffer.Length) > 0)
                                   {
                                       memory.Write(buffer, 0, buffer.Length);
                                   }|]
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenALoopCopiesADecompressionStreamIntoMemory()
    {
        return AnalyzerTestRunner.VerifyAsync<DecompressionWithoutBoundAnalyzer>("""
                           using System.IO;
                           using System.IO.Compression;

                           class C
                           {
                               void Run(Stream source, int count)
                               {
                                   var memory = new MemoryStream();
                                   var gzip = new GZipStream(source, CompressionMode.Decompress);
                                   while (count > 0)
                                   {
                                       [|gzip.CopyTo(memory)|];
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLoopReadsFromTheMemoryStreamWithCopyTo()
    {
        return AnalyzerTestRunner.VerifyAsync<DecompressionWithoutBoundAnalyzer>("""
                           using System.IO;
                           using System.IO.Compression;

                           class C
                           {
                               void Run(Stream source, Stream destination)
                               {
                                   var memory = new MemoryStream();
                                   var buffer = new byte[1024];
                                   var gzip = new GZipStream(source, CompressionMode.Decompress);
                                   while (gzip.Read(buffer, 0, buffer.Length) > 0)
                                   {
                                       memory.CopyTo(destination);
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenThrowIfGreaterThanChecksOnlyTheBufferLength()
    {
        return AnalyzerTestRunner.VerifyAsync<DecompressionWithoutBoundAnalyzer>("""
            using System;
            using System.IO;
            using System.IO.Compression;

            class C
            {
                void Run(Stream source)
                {
                    var memory = new MemoryStream();
                    var buffer = new byte[1024];
                    var gzip = new GZipStream(source, CompressionMode.Decompress);
                    int read;
                    {|E128267:while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        ArgumentOutOfRangeException.ThrowIfGreaterThan(read, buffer.Length);
                        memory.Write(buffer, 0, read);
                    }|}
                }
            }
            """);
    }
}
