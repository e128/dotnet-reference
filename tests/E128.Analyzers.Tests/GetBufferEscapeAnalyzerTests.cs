using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class GetBufferEscapeAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheRawBufferIsReturned()
    {
        return AnalyzerTestRunner.VerifyAsync<GetBufferNotVisibleAnalyzer>("""
                           using System.IO;

                           class C
                           {
                               byte[] M()
                               {
                                   var stream = new MemoryStream(new byte[8], 0, 8, true, true);
                                   return {|E128192:stream.GetBuffer()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheRawBufferBecomesAnArgument()
    {
        return AnalyzerTestRunner.VerifyAsync<GetBufferNotVisibleAnalyzer>("""
                           using System.IO;

                           class C
                           {
                               void Use(byte[] buffer)
                               {
                               }

                               void M()
                               {
                                   var stream = new MemoryStream(new byte[8], 0, 8, true, true);
                                   Use({|E128192:stream.GetBuffer()|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheRawBufferIsStoredInAField()
    {
        return AnalyzerTestRunner.VerifyAsync<GetBufferNotVisibleAnalyzer>("""
                           using System.IO;

                           class C
                           {
                               private byte[] _buffer = [];

                               void M()
                               {
                                   var stream = new MemoryStream(new byte[8], 0, 8, true, true);
                                   _buffer = {|E128192:stream.GetBuffer()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheRawBufferStaysLocal()
    {
        return AnalyzerTestRunner.VerifyAsync<GetBufferNotVisibleAnalyzer>("""
                           using System.IO;

                           class C
                           {
                               void M()
                               {
                                   var stream = new MemoryStream(new byte[8], 0, 8, true, true);
                                   var buffer = stream.GetBuffer();
                                   _ = buffer.Length;
                               }
                           }
                           """);
    }
}
