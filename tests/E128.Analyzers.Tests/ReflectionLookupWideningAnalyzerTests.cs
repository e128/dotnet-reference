using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ReflectionLookupWideningAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenGetGenericArgumentsRunsInLoop()
    {
        return AnalyzerTestRunner.VerifyAsync<ReflectionLookupInLoopAnalyzer>("""
            using System;
            using System.Collections.Generic;

            class C
            {
                void M(IReadOnlyList<object> items)
                {
                    foreach (object item in items)
                    {
                        var arguments = {|E128207:typeof(C).GetGenericArguments()|};
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenGetPropertiesRunsInLoop()
    {
        return AnalyzerTestRunner.VerifyAsync<ReflectionLookupInLoopAnalyzer>("""
            using System;
            using System.Collections.Generic;

            class C
            {
                void M(IReadOnlyList<object> items, Type type)
                {
                    foreach (object item in items)
                    {
                        var properties = {|E128207:type.GetProperties()|};
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenGetCustomAttributesRunsInLoop()
    {
        return AnalyzerTestRunner.VerifyAsync<ReflectionLookupInLoopAnalyzer>("""
            using System;
            using System.Collections.Generic;

            class C
            {
                void M(IReadOnlyList<object> items, Type type)
                {
                    foreach (object item in items)
                    {
                        var attributes = {|E128207:type.GetCustomAttributes(false)|};
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenGetGenericArgumentsRunsOutsideLoop()
    {
        return AnalyzerTestRunner.VerifyAsync<ReflectionLookupInLoopAnalyzer>("""
            using System;

            class C
            {
                Type[] M(Type type)
                {
                    return type.GetGenericArguments();
                }
            }
            """);
    }
}
