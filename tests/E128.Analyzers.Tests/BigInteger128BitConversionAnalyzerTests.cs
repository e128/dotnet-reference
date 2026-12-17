using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BigInteger128BitConversionAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_BigIntegerArithmeticInConversionHelper()
    {
        return AnalyzerTestRunner.VerifyAsync<BigInteger128BitConversionAnalyzer>("""
            using System;
            using System.Numerics;

            class C
            {
                private static readonly BigInteger Base = BigInteger.Pow(2, 64);

                static BigInteger ToBigInteger(long upper, ulong lower)
                {
                    return {|E128407:(BigInteger)upper * Base + lower|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_DivRemInConversionHelper()
    {
        return AnalyzerTestRunner.VerifyAsync<BigInteger128BitConversionAnalyzer>("""
            using System;
            using System.Numerics;

            class C
            {
                private static readonly BigInteger Base = BigInteger.Pow(2, 64);

                static Int128 ToInt128(BigInteger value)
                {
                    var upper = {|E128407:BigInteger.DivRem(value, Base, out _)|};
                    return (Int128)upper;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_PowInsideLoop()
    {
        return AnalyzerTestRunner.VerifyAsync<BigInteger128BitConversionAnalyzer>("""
            using System.Numerics;

            class C
            {
                static BigInteger M(int count)
                {
                    BigInteger result = BigInteger.Zero;
                    for (var i = 0; i < count; i++)
                    {
                        result += {|E128407:BigInteger.Pow(2, i)|};
                    }

                    return result;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ConstructionInsideLoop()
    {
        return AnalyzerTestRunner.VerifyAsync<BigInteger128BitConversionAnalyzer>("""
            using System.Numerics;

            class C
            {
                static void M(int count)
                {
                    for (var i = 0; i < count; i++)
                    {
                        var value = {|E128407:new BigInteger(i)|};
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenPowInitializesStaticField()
    {
        return AnalyzerTestRunner.VerifyAsync<BigInteger128BitConversionAnalyzer>("""
            using System.Numerics;

            class C
            {
                private static readonly BigInteger Base = BigInteger.Pow(2, 64);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLoopHasConstantBound()
    {
        return AnalyzerTestRunner.VerifyAsync<BigInteger128BitConversionAnalyzer>("""
            using System.Numerics;

            class C
            {
                static void M()
                {
                    for (var i = 0; i < 3; i++)
                    {
                        var value = BigInteger.Pow(2, i);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTypeIsNotBigInteger()
    {
        return AnalyzerTestRunner.VerifyAsync<BigInteger128BitConversionAnalyzer>("""
            class Helper
            {
                public static object Pow(int value, int exponent) => value;
            }

            class C
            {
                static void M(int count)
                {
                    for (var i = 0; i < count; i++)
                    {
                        var value = Helper.Pow(2, i);
                    }
                }
            }
            """);
    }
}
