using System;
using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class GenericVirtualMethodCallAnalyzerBranchCoverageTests
{
    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new GenericVirtualMethodCallAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_CallInAbstractMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            abstract class Base
            {
                public abstract T Get<T>();
            }

            class C
            {
                int M(Base value)
                {
                    return {|E128410:value.Get<int>()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_CallInAggressiveInliningVoidMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            using System.Runtime.CompilerServices;

            interface IReader
            {
                T GetValue<T>(int index);
            }

            class C
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                void M(IReader reader)
                {
                    _ = {|E128410:reader.GetValue<int>(0)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_CallInLocalFunction()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            interface IReader
            {
                T GetValue<T>(int index);
            }

            class C
            {
                int M(IReader reader)
                {
                    int Local() => {|E128410:reader.GetValue<int>(0)|};
                    return Local();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_CallInBlockAccessor()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            interface IReader
            {
                T GetValue<T>(int index);
            }

            class C
            {
                private readonly IReader _reader;

                int Value
                {
                    get
                    {
                        return {|E128410:_reader.GetValue<int>(0)|};
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_CallOnImplicitThis()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            class Base
            {
                public virtual T Get<T>() => default!;
            }

            class C : Base
            {
                public override T Get<T>() => default!;

                int M() => {|E128410:Get<int>()|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_CallInLambda()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            using System;

            interface IReader
            {
                T GetValue<T>(int index);
            }

            class C
            {
                void M(IReader reader)
                {
                    Func<int> value = () => reader.GetValue<int>(0);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_CallInFieldInitializer()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            interface IReader
            {
                T GetValue<T>(int index);
            }

            sealed class Reader : IReader
            {
                public T GetValue<T>(int index) => default!;
            }

            class C
            {
                private static readonly IReader Reader = new Reader();
                private readonly int _value = Reader.GetValue<int>(0);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_CallInConstantBoundLoop()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            interface IReader
            {
                T GetValue<T>(int index);
            }

            class C
            {
                void M(IReader reader)
                {
                    for (var i = 0; i < 3; i++)
                    {
                        _ = reader.GetValue<int>(i);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_CallInReferenceReturningMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            interface IReader
            {
                T GetValue<T>(int index);
            }

            class C
            {
                string M(IReader reader)
                {
                    return reader.GetValue<int>(0).ToString();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_CallInLongBlockReturningMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            interface IReader
            {
                T GetValue<T>(int index);
            }

            class C
            {
                int M(IReader reader)
                {
                    var a = 1;
                    var b = 2;
                    var c = 3;
                    var d = 4;
                    var e = 5;
                    var f = 6;
                    var g = 7;
                    var h = 8;
                    return reader.GetValue<int>(a + b + c + d + e + f + g + h);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_CallInMethodWithLoop()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            interface IReader
            {
                T GetValue<T>(int index);
            }

            class C
            {
                int M(IReader reader, int[] values)
                {
                    foreach (var value in values)
                    {
                        _ = value;
                    }

                    return reader.GetValue<int>(0);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_CallOnStaticGenericMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            class Reader
            {
                public static T Get<T>() => default!;
            }

            class C
            {
                int M()
                {
                    return Reader.Get<int>();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_CallInExpressionBodiedSwitchHelper()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            interface IReader
            {
                T GetValue<T>(int index);
            }

            class C
            {
                int M(IReader reader, int value) => value switch
                {
                    0 => reader.GetValue<int>(0),
                    _ => 0,
                };
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_CallInShortAggressiveInliningVoidMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            using System.Runtime.CompilerServices;

            interface IReader
            {
                T GetValue<T>(int index);
            }

            class C
            {
                [MethodImpl((short)256)]
                void M(IReader reader)
                {
                    _ = {|E128410:reader.GetValue<int>(0)|};
                }
            }
            """);
    }
}
