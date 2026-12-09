using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DecompressionBoundCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<DecompressionWithoutBoundAnalyzer, DecompressionBoundCodeFixProvider>(
            source,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<DecompressionWithoutBoundAnalyzer, DecompressionBoundCodeFixProvider>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_BoundsBothWritesInAWhileLoop()
    {
        return VerifyFixAsync(
            """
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
                        memory.Write(buffer, 0, read);
                        if (read > 512)
                        {
                            memory.Write(buffer, 0, read);
                        }
                    }|}
                }
            }
            """,
            """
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
                    var total = 0;
                    while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        memory.Write(buffer, 0, read);
                        total += read;
                        ArgumentOutOfRangeException.ThrowIfGreaterThan(total, 1_073_741_824);
                        if (read > 512)
                        {
                            memory.Write(buffer, 0, read);
                            total += read;
                            ArgumentOutOfRangeException.ThrowIfGreaterThan(total, 1_073_741_824);
                        }
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_BoundsASingleWrite()
    {
        return VerifyFixAsync(
            """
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
                        memory.Write(buffer, 0, read);
                    }|}
                }
            }
            """,
            """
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
                    var total = 0;
                    while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        memory.Write(buffer, 0, read);
                        total += read;
                        ArgumentOutOfRangeException.ThrowIfGreaterThan(total, 1_073_741_824);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_UsesTheConfiguredOutputCap()
    {
        return CodeFixTestRunner.RunAsync<DecompressionWithoutBoundAnalyzer, DecompressionBoundCodeFixProvider>(
            """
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
                        memory.Write(buffer, 0, read);
                    }|}
                }
            }
            """,
            """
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
                    var total = 0;
                    while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        memory.Write(buffer, 0, read);
                        total += read;
                        ArgumentOutOfRangeException.ThrowIfGreaterThan(total, 8_192);
                    }
                }
            }
            """,
            options: new CodeFixTestOptions
            {
                CompilerDiagnostics = CompilerDiagnostics.Warnings,
                AnalyzerConfig = ("/.editorconfig", "is_global = true\ne128_decompression_max_output_bytes = 8192"),
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForTheCopyToShape()
    {
        return VerifyNoFixAsync("""
                                using System.IO;
                                using System.IO.Compression;

                                class C
                                {
                                    void Run(Stream source)
                                    {
                                        var memory = new MemoryStream();
                                        var gzip = new GZipStream(source, CompressionMode.Decompress);
                                        {|E128267:gzip.CopyTo(memory)|};
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAnEarlierWriteIsNameableAndALaterWriteCountIsNot()
    {
        return VerifyNoFixAsync("""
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
                                            memory.Write(buffer, 0, read);
                                            memory.Write(buffer, 0, buffer.Length);
                                        }|}
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAWriteSitsInABracelessBody()
    {
        return VerifyNoFixAsync("""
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
                                            if (read > 512)
                                                memory.Write(buffer, 0, read);|}
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheWriteCountIsNotAnIdentifierOrLiteral()
    {
        return VerifyNoFixAsync("""
                                using System.IO;
                                using System.IO.Compression;

                                class C
                                {
                                    void Run(Stream source)
                                    {
                                        var memory = new MemoryStream();
                                        var buffer = new byte[1024];
                                        var gzip = new GZipStream(source, CompressionMode.Decompress);
                                        {|E128267:while (gzip.Read(buffer, 0, buffer.Length) > 0)
                                        {
                                            memory.Write(buffer, 0, buffer.Length);
                                        }|}
                                    }
                                }
                                """);
    }
}
