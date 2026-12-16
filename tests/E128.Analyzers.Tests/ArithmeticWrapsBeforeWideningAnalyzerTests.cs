using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ArithmeticWrapsBeforeWideningAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_UnsignedRangeSize()
    {
        return AnalyzerTestRunner.VerifyAsync<ArithmeticWrapsBeforeWideningAnalyzer>("""
            class C
            {
                long Size(uint a, uint b) => {|E128395:b - a + 1|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_IntAdditionAndMultiplication()
    {
        return AnalyzerTestRunner.VerifyAsync<ArithmeticWrapsBeforeWideningAnalyzer>("""
            class C
            {
                long Sum(int a, int b) => {|E128395:a + b|};
                long Product(int a, int b) { long result = {|E128395:a * b|}; return result; }
                long Mixed(int a, int b, long c) => c + {|E128395:a * b|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_EachWideningPosition()
    {
        return AnalyzerTestRunner.VerifyAsync<ArithmeticWrapsBeforeWideningAnalyzer>("""
            class C
            {
                long Take(long value) => value;

                void M(int a, int b, long field)
                {
                    long local;
                    local = {|E128395:a - b|};
                    field += {|E128395:a * b|};
                    Take({|E128395:a + b|});
                    bool compare = {|E128395:a * b|} > field;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ParenthesizedChainAndUncheckedBlock()
    {
        return AnalyzerTestRunner.VerifyAsync<ArithmeticWrapsBeforeWideningAnalyzer>("""
            class C
            {
                long Parenthesized(uint a, uint b, uint c) => ({|E128395:(a + b) * c|});
                long Unchecked(uint a, uint b) => unchecked({|E128395:a - b|});
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ThroughMembersAndMethodResults()
    {
        return AnalyzerTestRunner.VerifyAsync<ArithmeticWrapsBeforeWideningAnalyzer>("""
            using System.Collections.Generic;

            class C
            {
                int Count => 1;
                int Capacity => 1;
                int Next() => 1;

                long M(List<int> list) => {|E128395:list.Count * Capacity|};
                long N() => {|E128395:Next() + Count|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ExplicitCastOfWholeChain()
    {
        return AnalyzerTestRunner.VerifyAsync<ArithmeticWrapsBeforeWideningAnalyzer>("""
            class C
            {
                long M(int a, int b) => (long)({|E128395:a + b|});
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnOperandIsCastToLong()
    {
        return AnalyzerTestRunner.VerifyAsync<ArithmeticWrapsBeforeWideningAnalyzer>("""
            class C
            {
                long Cast(uint a, uint b) => (long)b - a + 1;
                long CastProduct(int a, int b) => (long)a * b;
                long Wide(uint a, long b) => a + b;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForConstantOperands()
    {
        return AnalyzerTestRunner.VerifyAsync<ArithmeticWrapsBeforeWideningAnalyzer>("""
            class C
            {
                const int Minute = 60;
                long K() => 1000 * 60;
                long Product() => 100000 * 100000L;
                long Named() => Minute * 1000;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForChainWithOneNonConstantOperand()
    {
        return AnalyzerTestRunner.VerifyAsync<ArithmeticWrapsBeforeWideningAnalyzer>("""
            class C
            {
                long Next(int count) => count + 1;
                long Millis(int seconds) => seconds * 1000;
                long Offset(uint value) => value - 1;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_InCheckedContext()
    {
        return AnalyzerTestRunner.VerifyAsync<ArithmeticWrapsBeforeWideningAnalyzer>("""
            class C
            {
                long Checked(uint a, uint b) => checked(b - a + 1);
                long Block(int a, int b)
                {
                    checked
                    {
                        return a * b;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForOperandsNarrowerThanInt()
    {
        return AnalyzerTestRunner.VerifyAsync<ArithmeticWrapsBeforeWideningAnalyzer>("""
            class C
            {
                long Bytes(byte a, byte b) => a * b;
                long Shorts(short a, short b) => a + b;
                long Chars(char a, char b) => a - b;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenResultStaysNarrow()
    {
        return AnalyzerTestRunner.VerifyAsync<ArithmeticWrapsBeforeWideningAnalyzer>("""
            class C
            {
                int Narrow(int a, int b) => a + b;
                uint Unsigned(uint a, uint b) => b - a + 1;
                double Floating(int a, int b) => a * b;
                int? Lifted(int? a, int? b) => a + b;
                bool Compare(int a, int b) => a + b > 0;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForDivisionAndShifts()
    {
        return AnalyzerTestRunner.VerifyAsync<ArithmeticWrapsBeforeWideningAnalyzer>("""
            class C
            {
                long Divide(int a, int b) => a / b;
                long Modulo(int a, int b) => a % b;
                long Shift(int a, int b) => a << b;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForUserDefinedOperator()
    {
        return AnalyzerTestRunner.VerifyAsync<ArithmeticWrapsBeforeWideningAnalyzer>("""
            struct Meters
            {
                public static implicit operator long(Meters value) => 0;
                public static Meters operator +(Meters left, Meters right) => left;
            }

            class C
            {
                long M(Meters a, Meters b) => a + b;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCodeIsGenerated()
    {
        return AnalyzerTestRunner.VerifyAsync<ArithmeticWrapsBeforeWideningAnalyzer>("""
            // <auto-generated/>
            class C
            {
                long Size(uint a, uint b) => b - a + 1;
            }
            """);
    }
}
