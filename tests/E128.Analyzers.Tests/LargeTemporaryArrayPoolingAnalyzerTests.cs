using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class LargeTemporaryArrayPoolingAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenALargeByteBufferUsesTheHeap()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeTemporaryArrayPoolingAnalyzer>("""
                           class C
                           {
                               void M()
                               {
                                   byte[] buffer = {|E128345:new byte[8192]|};
                                   buffer[0] = 1;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBufferIsSmall()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeTemporaryArrayPoolingAnalyzer>("""
                           class C
                           {
                               void M()
                               {
                                   byte[] buffer = new byte[16];
                                   buffer[0] = 1;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBufferEscapes()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeTemporaryArrayPoolingAnalyzer>("""
                           class C
                           {
                               byte[] M()
                               {
                                   byte[] buffer = new byte[8192];
                                   return buffer;
                               }
                           }
                           """);
    }
}
