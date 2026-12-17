using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ConvertChangeTypeInLoopAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_InsideForeachLoop()
    {
        return AnalyzerTestRunner.VerifyAsync<ConvertChangeTypeInLoopAnalyzer>("""
            using System;

            class C
            {
                void M(object[] values)
                {
                    foreach (var value in values)
                    {
                        var result = {|E128404:Convert.ChangeType(value, typeof(int))|};
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_InsideForLoop()
    {
        return AnalyzerTestRunner.VerifyAsync<ConvertChangeTypeInLoopAnalyzer>("""
            using System;

            class C
            {
                void M(object[] values)
                {
                    for (var i = 0; i < values.Length; i++)
                    {
                        var result = {|E128404:Convert.ChangeType(values[i], typeof(int))|};
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_OutsideLoop()
    {
        return AnalyzerTestRunner.VerifyAsync<ConvertChangeTypeInLoopAnalyzer>("""
            using System;

            class C
            {
                object M(object value)
                {
                    return Convert.ChangeType(value, typeof(int));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenForLoopHasConstantBound()
    {
        return AnalyzerTestRunner.VerifyAsync<ConvertChangeTypeInLoopAnalyzer>("""
            using System;

            class C
            {
                void M(object value)
                {
                    for (var i = 0; i < 3; i++)
                    {
                        var result = Convert.ChangeType(value, typeof(int));
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCustomMethodSharesTheName()
    {
        return AnalyzerTestRunner.VerifyAsync<ConvertChangeTypeInLoopAnalyzer>("""
            class Converter
            {
                public static object ChangeType(object value, System.Type type) => value;
            }

            class C
            {
                void M(object[] values)
                {
                    foreach (var value in values)
                    {
                        var result = Converter.ChangeType(value, typeof(int));
                    }
                }
            }
            """);
    }
}
