using System;
using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BigInteger128BitConversionAnalyzerBranchCoverageTests
{
    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new BigInteger128BitConversionAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ConstructorWithBigIntegerParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<BigInteger128BitConversionAnalyzer>("""
            using System;
            using System.Numerics;

            class C
            {
                private static readonly BigInteger Base = BigInteger.Pow(2, 64);

                public C(BigInteger value)
                {
                    var upper = {|E128407:BigInteger.DivRem(value, Base, out _)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ConversionOperator()
    {
        return AnalyzerTestRunner.VerifyAsync<BigInteger128BitConversionAnalyzer>("""
            using System;
            using System.Numerics;

            struct Wrapper
            {
                public BigInteger Value;

                public static explicit operator Int128(Wrapper value)
                {
                    return (Int128){|E128407:BigInteger.DivRem(value.Value, 10, out _)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_Operator()
    {
        return AnalyzerTestRunner.VerifyAsync<BigInteger128BitConversionAnalyzer>("""
            using System.Numerics;

            struct Wrapper
            {
                public BigInteger Value;

                public static BigInteger operator +(Wrapper left, Wrapper right)
                {
                    return {|E128407:BigInteger.Add(left.Value, right.Value)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_PropertyGetter()
    {
        return AnalyzerTestRunner.VerifyAsync<BigInteger128BitConversionAnalyzer>("""
            using System;
            using System.Numerics;

            class C
            {
                public static Int128 Value
                {
                    get
                    {
                        return (Int128){|E128407:BigInteger.DivRem(BigInteger.One, 10, out _)|};
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_LocalFunction()
    {
        return AnalyzerTestRunner.VerifyAsync<BigInteger128BitConversionAnalyzer>("""
            using System;
            using System.Numerics;

            class C
            {
                static Int128 M(BigInteger value)
                {
                    Int128 Local() => (Int128){|E128407:BigInteger.DivRem(value, 10, out _)|};
                    return Local();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_HelperWithBigIntegerParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<BigInteger128BitConversionAnalyzer>("""
            using System.Numerics;

            class C
            {
                static void M(BigInteger value)
                {
                    var result = {|E128407:BigInteger.Pow(2, 3)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ConversionNamedHelpers()
    {
        return AnalyzerTestRunner.VerifyAsync<BigInteger128BitConversionAnalyzer>("""
            using System.Numerics;

            class C
            {
                static void ConvertValue(int exponent)
                {
                    var first = {|E128407:BigInteger.Pow(2, exponent)|};
                }

                static void FromValue(int exponent)
                {
                    var second = {|E128407:BigInteger.Pow(2, exponent)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ParenthesizedNestedBinary()
    {
        return AnalyzerTestRunner.VerifyAsync<BigInteger128BitConversionAnalyzer>("""
            using System.Numerics;

            class C
            {
                private static readonly BigInteger Base = BigInteger.Pow(2, 64);

                static BigInteger ToValue(long upper, ulong lower)
                {
                    return {|E128407:(((BigInteger)upper) * Base) + lower|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_DecimalConversionHelper()
    {
        return AnalyzerTestRunner.VerifyAsync<BigInteger128BitConversionAnalyzer>("""
            using System.Numerics;

            class C
            {
                static decimal M(int exponent)
                {
                    var value = {|E128407:BigInteger.Pow(2, exponent)|};
                    return (decimal)value;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_HelperWhoseBodyNamesInt128()
    {
        return AnalyzerTestRunner.VerifyAsync<BigInteger128BitConversionAnalyzer>("""
            using System;
            using System.Numerics;

            class C
            {
                static void M(int exponent)
                {
                    Int128 mask = 1;
                    var value = {|E128407:BigInteger.Pow(2, exponent)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenOperationIsInsideLambda()
    {
        return AnalyzerTestRunner.VerifyAsync<BigInteger128BitConversionAnalyzer>("""
            using System;
            using System.Numerics;

            class C
            {
                static Func<int> M() => () => BigInteger.Pow(2, 3).GetHashCode();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenObjectCreationIsNotBigInteger()
    {
        return AnalyzerTestRunner.VerifyAsync<BigInteger128BitConversionAnalyzer>("""
            class C
            {
                static void M(int count)
                {
                    for (var i = 0; i < count; i++)
                    {
                        var value = new object();
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenInstanceMethodRunsInLoop()
    {
        return AnalyzerTestRunner.VerifyAsync<BigInteger128BitConversionAnalyzer>("""
            using System.Numerics;

            class C
            {
                static void M(int count)
                {
                    for (var i = 0; i < count; i++)
                    {
                        var value = BigInteger.One;
                        _ = value.GetHashCode();
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_DestructorContainingBigInteger()
    {
        return AnalyzerTestRunner.VerifyAsync<BigInteger128BitConversionAnalyzer>("""
            using System.Numerics;

            class C
            {
                ~C()
                {
                    var value = BigInteger.Pow(2, 3);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_OnTargetWithout128BitTypes()
    {
        return AnalyzerTestRunner.VerifyAsync<BigInteger128BitConversionAnalyzer>(
            """
            class C
            {
            }
            """,
            options: new AnalyzerTestOptions { References = ReferenceAssemblies.NetStandard.NetStandard20 });
    }
}
