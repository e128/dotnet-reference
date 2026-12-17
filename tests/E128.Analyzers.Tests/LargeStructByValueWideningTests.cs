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
                static {|E128217:decimal|} M() => 1m;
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
                static {|E128217:Pair|} M() => default;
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
            """);
    }
}
