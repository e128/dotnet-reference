using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class GenericSwitchBoxingAnalyzerBranchCoverageTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenRecursivePatternTestsConcreteType()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericSwitchBoxingAnalyzer>("""
            class C
            {
                int M<T>(T value)
                {
                    return {|E128400:value switch
                    {
                        int { } number => number,
                        _ => 0
                    }|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenBinaryPatternTestsConcreteTypes()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericSwitchBoxingAnalyzer>("""
            class C
            {
                long M<T>(T value)
                {
                    return {|E128400:value switch
                    {
                        int or long => 1,
                        _ => 0
                    }|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenParenthesizedPatternTestsConcreteType()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericSwitchBoxingAnalyzer>("""
            class C
            {
                int M<T>(T value)
                {
                    return {|E128400:value switch
                    {
                        (int number) => number,
                        _ => 0
                    }|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSwitchStatementHasOnlyDefaultLabel()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericSwitchBoxingAnalyzer>("""
            class C
            {
                int M<T>(T value)
                {
                    switch (value)
                    {
                        default:
                            return 0;
                    }
                }
            }
            """);
    }
}
