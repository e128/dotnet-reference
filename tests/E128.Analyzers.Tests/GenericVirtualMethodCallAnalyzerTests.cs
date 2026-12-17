using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class GenericVirtualMethodCallAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_InterfaceGenericMethodCall()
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
                    return {|E128410:reader.GetValue<int>(0)|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_VirtualGenericMethodWithOverride()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            class Base
            {
                public virtual T Get<T>() => default!;
            }

            class Derived : Base
            {
                public override T Get<T>() => default!;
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
    public Task Reports_CallInsideLoop()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            using System.Collections.Generic;

            interface IReader
            {
                T GetValue<T>(int index);
            }

            class C
            {
                void M(IReader reader, IReadOnlyList<int> indexes)
                {
                    foreach (var index in indexes)
                    {
                        _ = {|E128410:reader.GetValue<int>(index)|};
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_SealedOverride()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            class Base
            {
                public virtual T Get<T>() => default!;
            }

            sealed class Derived : Base
            {
                public sealed override T Get<T>() => default!;
            }

            class C
            {
                int M(Derived value)
                {
                    return value.Get<int>();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_NonGenericVirtualMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            interface IReader
            {
                int GetValue();
            }

            class C
            {
                int M(IReader reader)
                {
                    return reader.GetValue();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_NonVirtualGenericMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            class Reader
            {
                public T GetValue<T>() => default!;
            }

            class C
            {
                int M(Reader reader)
                {
                    return reader.GetValue<int>();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_SourceVirtualMethodWithNoOverrides()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            class Reader
            {
                public virtual T GetValue<T>() => default!;
            }

            class C
            {
                int M(Reader reader)
                {
                    return reader.GetValue<int>();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_CallOutsideHotPath()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericVirtualMethodCallAnalyzer>("""
            class Reader
            {
                public virtual T GetValue<T>() => default!;
            }

            class Derived : Reader
            {
                public override T GetValue<T>() => default!;
            }

            class C
            {
                void M(Reader reader)
                {
                    var value = reader.GetValue<int>();
                    System.Console.WriteLine(value);
                }
            }
            """);
    }
}
