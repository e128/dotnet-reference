using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ExpressionCompileInGenericCodeAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenGenericClassCompilesLambda()
    {
        return AnalyzerTestRunner.VerifyAsync<ExpressionCompileInGenericCodeAnalyzer>("""
            using System;
            using System.Linq.Expressions;

            class C<T>
            {
                Func<int, int> M()
                {
                    var parameter = Expression.Parameter(typeof(int), "value");
                    return {|E128405:Expression.Lambda<Func<int, int>>(Expression.Add(parameter, Expression.Constant(1)), parameter).Compile()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenGenericMethodCompilesLambda()
    {
        return AnalyzerTestRunner.VerifyAsync<ExpressionCompileInGenericCodeAnalyzer>("""
            using System;
            using System.Linq.Expressions;

            class C
            {
                Func<T, T> M<T>()
                {
                    var parameter = Expression.Parameter(typeof(T), "value");
                    return {|E128405:Expression.Lambda<Func<T, T>>(parameter, parameter).Compile()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCodeIsNotGeneric()
    {
        return AnalyzerTestRunner.VerifyAsync<ExpressionCompileInGenericCodeAnalyzer>("""
            using System;
            using System.Linq.Expressions;

            class C
            {
                Func<int, int> M()
                {
                    var parameter = Expression.Parameter(typeof(int), "value");
                    return Expression.Lambda<Func<int, int>>(Expression.Add(parameter, Expression.Constant(1)), parameter).Compile();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenInterpretedCompileOverloadIsUsed()
    {
        return AnalyzerTestRunner.VerifyAsync<ExpressionCompileInGenericCodeAnalyzer>("""
            using System;
            using System.Linq.Expressions;

            class C<T>
            {
                Func<int, int> M()
                {
                    var parameter = Expression.Parameter(typeof(int), "value");
                    return Expression.Lambda<Func<int, int>>(Expression.Add(parameter, Expression.Constant(1)), parameter).Compile(true);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCustomExpressionTypeSharesTheNames()
    {
        return AnalyzerTestRunner.VerifyAsync<ExpressionCompileInGenericCodeAnalyzer>("""
            using System;

            class FakeLambda
            {
                public Func<int> Compile() => () => 0;
            }

            static class FakeExpression
            {
                public static FakeLambda Lambda() => new FakeLambda();
            }

            class C<T>
            {
                Func<int> M()
                {
                    return FakeExpression.Lambda().Compile();
                }
            }
            """);
    }
}
