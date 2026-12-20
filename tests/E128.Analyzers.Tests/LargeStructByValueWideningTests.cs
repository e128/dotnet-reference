using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class LargeStructByValueWideningTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task DecimalParameter_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            class C
            {
                void M({|E128217:decimal value|})
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task GuidParameter_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            using System;

            class C
            {
                void M({|E128217:Guid value|})
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Int128Parameter_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            using System;

            class C
            {
                void M({|E128217:Int128 value|})
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SixteenByteSourceStructParameter_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            struct Pair
            {
                public long A;
                public long B;
            }

            class C
            {
                void M({|E128217:Pair value|})
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DecimalReturn_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            class C
            {
                private static decimal _value;

                static {|E128217:decimal|} M() => _value;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DecimalLiteralReturn_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            class C
            {
                static decimal M() => 1m;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task GuidReturn_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            using System;

            class C
            {
                static {|E128217:Guid|} M() => Guid.Empty;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task GuidFactoryReturn_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            using System;

            class C
            {
                static Guid M() => Guid.NewGuid();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SixteenByteSourceStructReturnInHotHelper_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            struct Pair
            {
                public long A;
                public long B;
            }

            class C
            {
                private static Pair _value;

                static {|E128217:Pair|} M() => _value;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SixteenByteSourceStructReturnFromFactory_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            struct Pair
            {
                public long A;
                public long B;
            }

            class C
            {
                static Pair M() => new Pair();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SixteenByteSourceStructReturnFromTargetTypedFactory_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            struct Pair
            {
                public long A;
                public long B;
            }

            class C
            {
                static Pair M() => new();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SixteenByteSourceStructReturnFromWithExpression_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            record struct Pair(long A, long B);

            class C
            {
                private static Pair _value;

                static Pair M() => _value with { A = 2 };
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SixteenByteSourceStructReturnFromCall_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            struct Pair
            {
                public long A;
                public long B;
            }

            class C
            {
                static Pair M() => Create();

                static Pair Create() => new Pair();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SixteenByteSourceStructReturnFromConditionalField_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            struct Pair
            {
                public long A;
                public long B;
            }

            class C
            {
                private static Pair _first;
                private static Pair _second;

                static {|E128217:Pair|} M(bool flag) => flag ? _first : _second;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SixteenByteSourceStructReturnFromConditionalFactory_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            struct Pair
            {
                public long A;
                public long B;
            }

            class C
            {
                private static Pair _first;

                static Pair M(bool flag) => flag ? _first : new Pair();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ThrowExpressionReturn_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            using System;

            struct Pair
            {
                public long A;
                public long B;
            }

            class C
            {
                static Pair M() => throw new InvalidOperationException();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ThrowStatementReturn_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            using System;

            struct Pair
            {
                public long A;
                public long B;
            }

            class C
            {
                static Pair M()
                {
                    throw new InvalidOperationException();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task BlockReturnFromField_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            struct Pair
            {
                public long A;
                public long B;
            }

            class C
            {
                private static Pair _value;

                static {|E128217:Pair|} M()
                {
                    return _value;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task BlockReturnFromFactory_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            struct Pair
            {
                public long A;
                public long B;
            }

            class C
            {
                static Pair M()
                {
                    return new Pair();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ConditionalBlockReturnFromFactory_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            struct Pair
            {
                public long A;
                public long B;
            }

            class C
            {
                private static Pair _value;

                static Pair M(bool flag)
                {
                    if (flag)
                    {
                        return _value;
                    }

                    return new Pair();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task EightByteStructParameter_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            struct Small
            {
                public long A;
            }

            class C
            {
                void M(Small value)
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ValueTaskReturn_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            using System.Threading.Tasks;

            class C
            {
                static ValueTask<int> M() => default;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task LongBlockHelperReturn_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            struct Pair
            {
                public long A;
                public long B;
            }

            class C
            {
                static Pair M()
                {
                    var first = new Pair();
                    return first;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task InterfaceReturn_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<LargeStructByValueAnalyzer>("""
            interface IValue
            {
                decimal Get();
            }

            sealed class Value : IValue
            {
                private decimal _value;

                public decimal Get()
                {
                    return _value;
                }
            }
            """);
    }
}
