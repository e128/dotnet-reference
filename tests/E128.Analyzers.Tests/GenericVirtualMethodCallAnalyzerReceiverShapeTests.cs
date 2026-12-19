using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class GenericVirtualMethodCallAnalyzerReceiverShapeTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheReceiverIsNullConditional()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            interface IReader
            {
                T GetValue<T>(int index);
            }

            class C
            {
                int M(IReader? reader) => reader?{|E128410:.GetValue<int>(0)|} ?? 0;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLoopAndStatementsSitInsideANestedLambda()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            using System;

            interface IReader
            {
                T GetValue<T>(int index);
            }

            class C
            {
                int M(IReader reader)
                {
                    Func<int> total = () =>
                    {
                        var a = 1;
                        var b = 2;
                        var c = 3;
                        var d = 4;
                        var e = 5;
                        var f = 6;
                        var g = 7;
                        var h = 8;
                        for (var i = 0; i < a + b + c + d + e + f + g + h; i++)
                        {
                            a += i;
                        }

                        return a;
                    };

                    return {|E128410:reader.GetValue<int>(0)|} + total();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCallIsInAConstructor()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            interface IReader
            {
                T GetValue<T>(int index);
            }

            class C
            {
                private readonly int _value;

                C(IReader reader)
                {
                    _value = reader.GetValue<int>(0);
                }

                int Value => _value;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenOtherAttributesAndNoInliningMarkAVoidMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            using System;
            using System.Runtime.CompilerServices;

            interface IReader
            {
                T GetValue<T>(int index);
            }

            class C
            {
                [Obsolete("Use another method.")]
                [MethodImpl(MethodImplOptions.NoInlining)]
                void M(IReader reader)
                {
                    _ = reader.GetValue<int>(0);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReceiverIsAConstrainedTypeParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            interface IReader
            {
                T GetValue<T>(int index);
            }

            class C
            {
                int M<TReader>(TReader reader) where TReader : IReader => reader.GetValue<int>(0);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReceiverClassIsSealed()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            class Base
            {
                public virtual T Get<T>() => default!;
            }

            sealed class Leaf : Base
            {
            }

            class C
            {
                int M(Leaf leaf) => leaf.Get<int>();
            }
            """);
    }
}
