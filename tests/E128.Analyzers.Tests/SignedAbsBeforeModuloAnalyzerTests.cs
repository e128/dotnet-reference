using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SignedAbsBeforeModuloAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnIntAbsResultFeedsModulo()
    {
        return AnalyzerTestRunner.VerifyAsync<SignedAbsBeforeModuloAnalyzer>("""
                           using System;

                           class C
                           {
                               int M(int value)
                               {
                                   return {|E128344:Math.Abs(value) % 10|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenALongAbsResultFeedsModulo()
    {
        return AnalyzerTestRunner.VerifyAsync<SignedAbsBeforeModuloAnalyzer>("""
                           using System;

                           class C
                           {
                               long M(long value)
                               {
                                   return {|E128344:Math.Abs(value) % 10|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheValueIsFloatingPoint()
    {
        return AnalyzerTestRunner.VerifyAsync<SignedAbsBeforeModuloAnalyzer>("""
                           using System;

                           class C
                           {
                               double M(double value)
                               {
                                   return Math.Abs(value) % 10;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheAbsResultIsWidened()
    {
        return AnalyzerTestRunner.VerifyAsync<SignedAbsBeforeModuloAnalyzer>("""
                           using System;

                           class C
                           {
                               long M(int value)
                               {
                                   return (long)Math.Abs(value) % 10;
                               }
                           }
                           """);
    }
}
