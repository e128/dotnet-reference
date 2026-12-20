using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DecompressionWithoutBoundBranchTests
{
    private static Task VerifyAsync(string source)
    {
        return AnalyzerTestRunner.VerifyAsync<DecompressionWithoutBoundAnalyzer>(source);
    }

    private static string Wrap(string body, string streamType = "GZipStream")
    {
        return $$"""
            using System;
            using System.IO;
            using System.IO.Compression;
            using System.Threading.Tasks;

            class Limits
            {
                public long MaxBytes;
                public long ByteLimit;
                public long Capacity;
                public long UpperBound;
                public long Size;
                public long Total;
            }

            static class Guard
            {
                public static void ThrowIfGreaterThan(long value, long other)
                {
                }
            }

            class PooledMemory : MemoryStream
            {
            }

            class Unzipper : GZipStream
            {
                public Unzipper(Stream inner) : base(inner, CompressionMode.Decompress)
                {
                }

                public static void CopyTo(MemoryStream target)
                {
                }
            }

            class C
            {
                async Task Run(Stream source, long max, long[] totals, Limits limits)
                {
                    var memory = new MemoryStream();
                    var buffer = new byte[1024];
                    var gzip = new {{streamType}}(source, CompressionMode.Decompress);
                    int read = 0;
                    long total = 0;
                    uint totalSmall = 0;
                    ulong totalWide = 0;
                    {{body}}
                    await Task.CompletedTask;
                }
            }
            """;
    }

    private static string GuardedWhile(string condition, string open, string close)
    {
        return $$"""
            {{open}}while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
            {
                if ({{condition}})
                {
                    break;
                }

                memory.Write(buffer, 0, read);
            }{{close}}
            """;
    }

    private static string TotalledWhile(string statements, string open, string close)
    {
        return $$"""
            {{open}}while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
            {
                {{statements}}
                memory.Write(buffer, 0, read);
            }{{close}}
            """;
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("total >= max")]
    [InlineData("total < max")]
    [InlineData("max <= total")]
    [InlineData("memory.Position >= limits.Size")]
    [InlineData("(memory.Length) > limits.Size")]
    [InlineData("10 < total")]
    [InlineData("total > 5L")]
    [InlineData("totalSmall > 5U")]
    [InlineData("totalWide >= 5UL")]
    [InlineData("total > limits.MaxBytes")]
    [InlineData("total > limits.ByteLimit")]
    [InlineData("total > limits.Capacity")]
    [InlineData("total > limits.UpperBound")]
    public Task Silent_WhenAnIfInsideTheLoopComparesABound(string condition)
    {
        return VerifyAsync(Wrap(GuardedWhile(condition, string.Empty, string.Empty)));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("total > 0")]
    [InlineData("total > 0.5")]
    [InlineData("totalSmall > 0U")]
    [InlineData("read == 0")]
    [InlineData("total > limits.Size")]
    [InlineData("read + 1 > limits.Size")]
    public Task Reports_WhenTheIfComparisonIsNotABound(string condition)
    {
        return VerifyAsync(Wrap(GuardedWhile(condition, "[|", "|]")));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("total += read;\n    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(total, max);")]
    [InlineData("limits.Total += read;\n    ArgumentOutOfRangeException.ThrowIfGreaterThan(limits.Total, max);")]
    [InlineData("total += read;\n    ArgumentOutOfRangeException.ThrowIfGreaterThan((total), max);")]
    public Task Silent_WhenAThrowHelperChecksARunningTotal(string statements)
    {
        return VerifyAsync(Wrap(TotalledWhile(statements, string.Empty, string.Empty)));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("totals[0] += read;\n    ArgumentOutOfRangeException.ThrowIfGreaterThan(total, max);")]
    [InlineData("total = read;\n    ArgumentOutOfRangeException.ThrowIfGreaterThan(total, max);")]
    [InlineData("total += read;\n    ArgumentOutOfRangeException.ThrowIfGreaterThan(total + 1, max);")]
    [InlineData("total += read;\n    Guard.ThrowIfGreaterThan(total, max);")]
    public Task Reports_WhenTheThrowHelperIsNotARunningTotalCheck(string statements)
    {
        return VerifyAsync(Wrap(TotalledWhile(statements, "[|", "|]")));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheWhileConditionCarriesTheBound()
    {
        return VerifyAsync(Wrap("""
            while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0 && total < max)
            {
                memory.Write(buffer, 0, read);
            }
            """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenADoLoopHasNoBound()
    {
        return VerifyAsync(Wrap("""
            [|do
            {
                read = gzip.Read(buffer, 0, buffer.Length);
                memory.Write(buffer, 0, read);
            }
            while (read > 0);|]
            """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenADoLoopConditionCarriesTheBound()
    {
        return VerifyAsync(Wrap("""
            do
            {
                read = gzip.Read(buffer, 0, buffer.Length);
                memory.Write(buffer, 0, read);
            }
            while (read > 0 && total < max);
            """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAForLoopCountsToALiteral()
    {
        return VerifyAsync(Wrap("""
            [|for (var i = 0; i < 10; i++)
            {
                read = gzip.Read(buffer, 0, buffer.Length);
                memory.Write(buffer, 0, read);
            }|]
            """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheForConditionComparesABound()
    {
        return VerifyAsync(Wrap("""
            for (var i = 0; i < max; i++)
            {
                read = gzip.Read(buffer, 0, buffer.Length);
                memory.Write(buffer, 0, read);
            }
            """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAForWithoutConditionChecksABoundInsideTheBody()
    {
        return VerifyAsync(Wrap("""
            for (;;)
            {
                read = gzip.Read(buffer, 0, buffer.Length);
                if (total >= max)
                {
                    break;
                }

                memory.Write(buffer, 0, read);
            }
            """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAForWithoutConditionOnlyTestsForEndOfStream()
    {
        return VerifyAsync(Wrap("""
            [|for (;;)
            {
                read = gzip.Read(buffer, 0, buffer.Length);
                if (read == 0)
                {
                    break;
                }

                memory.Write(buffer, 0, read);
            }|]
            """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheLoopAwaitsReadAsyncAndWriteAsync()
    {
        return VerifyAsync(Wrap("""
            [|while ((read = await gzip.ReadAsync(buffer, 0, buffer.Length)) > 0)
            {
                await memory.WriteAsync(buffer, 0, read);
            }|]
            """));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("DeflateStream")]
    [InlineData("BrotliStream")]
    public Task Reports_ForEveryDecompressionStreamType(string streamType)
    {
        return VerifyAsync(Wrap(
            """
            [|while (gzip.Read(buffer, 0, buffer.Length) > 0)
            {
                memory.Write(buffer, 0, buffer.Length);
            }|]
            """,
            streamType));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenCopyToAsyncTargetsAMemoryStream()
    {
        return VerifyAsync(Wrap("await [|gzip.CopyToAsync(memory)|];"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenCopyToTargetsAMemoryStreamSubclass()
    {
        return VerifyAsync(Wrap("""
            var pooled = new PooledMemory();
            [|gzip.CopyTo(pooled)|];
            """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCopyToTargetsAPlainStream()
    {
        return VerifyAsync(Wrap("gzip.CopyTo(source);"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCopyReceiverIsNotADecompressionStream()
    {
        return VerifyAsync(Wrap("source.CopyTo(memory);"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCopyToIsAStaticMethodOfADecompressionSubclass()
    {
        return VerifyAsync(Wrap("Unzipper.CopyTo(memory);"));
    }
}
