using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class MemoryStreamRoundTripCopyAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenArrayIsWrappedOnlyToBeCopied()
    {
        return AnalyzerTestRunner.VerifyAsync<MemoryStreamRoundTripCopyAnalyzer>("""
                           using System.IO;
                           class C
                           {
                               byte[] M(byte[] bytes)
                               {
                                   return {|E128271:new MemoryStream(bytes).ToArray()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenReceiverIsParenthesized()
    {
        return AnalyzerTestRunner.VerifyAsync<MemoryStreamRoundTripCopyAnalyzer>("""
                           using System.IO;
                           class C
                           {
                               byte[] M(byte[] bytes)
                               {
                                   return {|E128271:(new MemoryStream(bytes)).ToArray()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenStreamIsHeldInALocal()
    {
        return AnalyzerTestRunner.VerifyAsync<MemoryStreamRoundTripCopyAnalyzer>("""
                           using System.IO;
                           class C
                           {
                               byte[] M(byte[] bytes)
                               {
                                   using var stream = new MemoryStream(bytes);
                                   return stream.ToArray();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCreationCarriesMoreThanOneArgument()
    {
        return AnalyzerTestRunner.VerifyAsync<MemoryStreamRoundTripCopyAnalyzer>("""
                           using System.IO;
                           class C
                           {
                               byte[] M(byte[] bytes)
                               {
                                   return new MemoryStream(bytes, writable: false).ToArray();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForOtherToArraySources()
    {
        return AnalyzerTestRunner.VerifyAsync<MemoryStreamRoundTripCopyAnalyzer>("""
                           using System.Collections.Generic;
                           class C
                           {
                               int[] M(List<int> items)
                               {
                                   return items.ToArray();
                               }
                           }
                           """);
    }
}
