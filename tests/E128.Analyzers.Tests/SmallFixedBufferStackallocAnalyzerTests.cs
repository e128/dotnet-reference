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
}
