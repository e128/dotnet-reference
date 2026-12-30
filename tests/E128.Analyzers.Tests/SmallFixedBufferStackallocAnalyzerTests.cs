using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SmallFixedBufferStackallocAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenASmallByteBufferUsesTheHeap()
    {
        return AnalyzerTestRunner.VerifyAsync<SmallFixedBufferStackallocAnalyzer>("""
                           class C
                           {
                               void M()
                               {
                                   byte[] buffer = {|E128341:new byte[16]|};
                                   buffer[0] = 1;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBufferIsLarge()
    {
        return AnalyzerTestRunner.VerifyAsync<SmallFixedBufferStackallocAnalyzer>("""
                           class C
                           {
                               void M()
                               {
                                   byte[] buffer = new byte[1024];
                                   buffer[0] = 1;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLengthIsNotConstant()
    {
        return AnalyzerTestRunner.VerifyAsync<SmallFixedBufferStackallocAnalyzer>("""
                           class C
                           {
                               void M(int length)
                               {
                                   byte[] buffer = new byte[length];
                                   buffer[0] = 1;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBufferEscapes()
    {
        return AnalyzerTestRunner.VerifyAsync<SmallFixedBufferStackallocAnalyzer>("""
                           class C
                           {
                               byte[] M()
                               {
                                   byte[] buffer = new byte[16];
                                   return buffer;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBufferIsPassedToAnArrayParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<SmallFixedBufferStackallocAnalyzer>("""
                           class C
                           {
                               void M()
                               {
                                   byte[] wav = new byte[28];
                                   Consume(wav);
                               }

                               private void Consume(byte[] content)
                               {
                                   _ = content;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBufferFeedsAnArrayParameterThroughARange()
    {
        return AnalyzerTestRunner.VerifyAsync<SmallFixedBufferStackallocAnalyzer>("""
                           class C
                           {
                               void M()
                               {
                                   byte[] wav = new byte[28];
                                   Consume(wav[..4]);
                               }

                               private void Consume(byte[] content)
                               {
                                   _ = content;
                               }
                           }
                           """);
    }

    [Theory]
    [InlineData("for (int i = 0; i < count; i++)")]
    [InlineData("while (count-- > 0)")]
    [InlineData("try { } finally")]
    [InlineData("try { } catch (System.Exception)")]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheDeclarationCannotUseStackStorage(string enclosingStatement)
    {
        return AnalyzerTestRunner.VerifyAsync<SmallFixedBufferStackallocAnalyzer>($$"""
                           class C
                           {
                               void M(int count)
                               {
                                   {{enclosingStatement}}
                                   {
                                       var buffer = new byte[16];
                                       buffer[0] = 1;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBufferCrossesAnAwait()
    {
        return AnalyzerTestRunner.VerifyAsync<SmallFixedBufferStackallocAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               async Task M()
                               {
                                   var buffer = new byte[16];
                                   await Task.Yield();
                                   buffer[0] = 1;
                               }
                           }
                           """);
    }

    [Theory]
    [InlineData("Memory<byte>")]
    [InlineData("ReadOnlyMemory<byte>")]
    [InlineData("Other.Span<byte>")]
    [Trait("Category", "CI")]
    public Task Silent_WhenAPassedBufferRequiresArrayStorage(string parameterType)
    {
        return AnalyzerTestRunner.VerifyAsync<SmallFixedBufferStackallocAnalyzer>($$"""
                           using System;

                           class C
                           {
                               void M()
                               {
                                   var buffer = new byte[16];
                                   Consume(buffer);
                               }

                               static void Consume({{parameterType}} value) { }
                           }

                           namespace Other
                           {
                               ref struct Span<T>
                               {
                                   public static implicit operator Span<T>(T[] value) => default;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBufferIsCapturedOrAliased()
    {
        return AnalyzerTestRunner.VerifyAsync<SmallFixedBufferStackallocAnalyzer>("""
                           using System;

                           class C
                           {
                               void M()
                               {
                                   var captured = new byte[16];
                                   Action action = () => captured[0] = 1;
                                   action();

                                   var aliased = new byte[16];
                                   object value = aliased;
                                   _ = value;
                               }
                           }
                           """);
    }

    [Theory]
    [InlineData("_ = buffer.AsMemory();")]
    [InlineData("_ = buffer[..4];")]
    [InlineData("ref byte first = ref buffer[0]; first = 1;")]
    [InlineData("Write(ref buffer[0]);")]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnElementOrTheBufferCanEscape(string use)
    {
        return AnalyzerTestRunner.VerifyAsync<SmallFixedBufferStackallocAnalyzer>($$"""
                           using System;

                           class C
                           {
                               void M()
                               {
                                   var buffer = new byte[16];
                                   {{use}}
                               }

                               static void Write(ref byte value) => value = 1;
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenASpanLocalChangesTheOverload()
    {
        return AnalyzerTestRunner.VerifyAsync<SmallFixedBufferStackallocAnalyzer>("""
                           using System;

                           class C
                           {
                               void M()
                               {
                                   var buffer = new byte[16];
                                   Consume(buffer);
                               }

                               static void Consume(scoped ReadOnlySpan<byte> value) { }
                               static void Consume(scoped Span<byte> value) { }
                           }
                           """);
    }

    [Theory]
    [InlineData("Span<byte>")]
    [InlineData("ReadOnlySpan<byte>")]
    [Trait("Category", "CI")]
    public Task Reports_WhenANamedArgumentBindsToAScopedFrameworkSpan(string parameterType)
    {
        return AnalyzerTestRunner.VerifyAsync<SmallFixedBufferStackallocAnalyzer>($$"""
                           using System;

                           class C
                           {
                               int M()
                               {
                                   var buffer = {|E128341:new byte[16]|};
                                   Consume(value: buffer, offset: 0);
                                   return buffer.Length;
                               }

                               static void Consume(int offset, scoped {{parameterType}} value) { }
                           }
                           """);
    }
}
