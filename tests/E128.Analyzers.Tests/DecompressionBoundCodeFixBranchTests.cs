using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DecompressionBoundCodeFixBranchTests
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
    public Task CodeFix_UsesTheSecondNameWhenAParameterTakesTheFirst()
    {
        return VerifyFixAsync(
            """
            using System.IO;
            using System.IO.Compression;

            class C
            {
                void Run(Stream source, int total)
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
                void Run(Stream source, int total)
                {
                    var memory = new MemoryStream();
                    var buffer = new byte[1024];
                    var gzip = new GZipStream(source, CompressionMode.Decompress);
                    int read;
                    var bytesTotal = 0;
                    while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        memory.Write(buffer, 0, read);
                        bytesTotal += read;
                        ArgumentOutOfRangeException.ThrowIfGreaterThan(bytesTotal, 1_073_741_824);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_UsesTheSecondNameWhenAFieldTakesTheFirst()
    {
        return VerifyFixAsync(
            """
            using System.IO;
            using System.IO.Compression;

            class C
            {
                public int total = 1;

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
                public int total = 1;

                void Run(Stream source)
                {
                    var memory = new MemoryStream();
                    var buffer = new byte[1024];
                    var gzip = new GZipStream(source, CompressionMode.Decompress);
                    int read;
                    var bytesTotal = 0;
                    while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        memory.Write(buffer, 0, read);
                        bytesTotal += read;
                        ArgumentOutOfRangeException.ThrowIfGreaterThan(bytesTotal, 1_073_741_824);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_UsesTheSecondNameWhenALocalFunctionTakesTheFirst()
    {
        return VerifyFixAsync(
            """
            using System.IO;
            using System.IO.Compression;

            class C
            {
                void Run(Stream source)
                {
                    void total()
                    {
                    }

                    var memory = new MemoryStream();
                    var buffer = new byte[1024];
                    var gzip = new GZipStream(source, CompressionMode.Decompress);
                    int read;
                    {|E128267:while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        memory.Write(buffer, 0, read);
                    }|}

                    total();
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
                    void total()
                    {
                    }

                    var memory = new MemoryStream();
                    var buffer = new byte[1024];
                    var gzip = new GZipStream(source, CompressionMode.Decompress);
                    int read;
                    var bytesTotal = 0;
                    while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        memory.Write(buffer, 0, read);
                        bytesTotal += read;
                        ArgumentOutOfRangeException.ThrowIfGreaterThan(bytesTotal, 1_073_741_824);
                    }

                    total();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenBothTotalNamesAreTaken()
    {
        return VerifyNoFixAsync("""
                                using System.IO;
                                using System.IO.Compression;

                                class C
                                {
                                    void Run(Stream source, int total, int bytesTotal)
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
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_BoundsAnAwaitedWriteAsync()
    {
        return VerifyFixAsync(
            """
            using System.IO;
            using System.IO.Compression;
            using System.Threading.Tasks;

            class C
            {
                async Task Run(Stream source)
                {
                    var memory = new MemoryStream();
                    var buffer = new byte[1024];
                    var gzip = new GZipStream(source, CompressionMode.Decompress);
                    int read;
                    {|E128267:while ((read = await gzip.ReadAsync(buffer, 0, buffer.Length)) > 0)
                    {
                        await memory.WriteAsync(buffer, 0, read);
                    }|}
                }
            }
            """,
            """
            using System;
            using System.IO;
            using System.IO.Compression;
            using System.Threading.Tasks;

            class C
            {
                async Task Run(Stream source)
                {
                    var memory = new MemoryStream();
                    var buffer = new byte[1024];
                    var gzip = new GZipStream(source, CompressionMode.Decompress);
                    int read;
                    var total = 0;
                    while ((read = await gzip.ReadAsync(buffer, 0, buffer.Length)) > 0)
                    {
                        await memory.WriteAsync(buffer, 0, read);
                        total += read;
                        ArgumentOutOfRangeException.ThrowIfGreaterThan(total, 1_073_741_824);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheOnlyWriteSitsInALambda()
    {
        return VerifyNoFixAsync("""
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
                                            Action<int> emit = count => memory.Write(buffer, 0, count);
                                            emit(read);
                                        }|}
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheOnlyWriteIsNotAStatementOfItsOwn()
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
                                            var pending = memory.WriteAsync(buffer, 0, read);
                                        }|}
                                    }
                                }
                                """);
    }
}
