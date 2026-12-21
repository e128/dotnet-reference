using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class GenericSwitchBoxingAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenUnconstrainedSwitchExpressionTestsValueType()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericSwitchBoxingAnalyzer>("""
            class C
            {
                int M<T>(T value)
                {
                    return {|E128400:value switch
                    {
                        int number => number,
                        _ => 0
                    }|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenUnconstrainedSwitchExpressionTestsEnum()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericSwitchBoxingAnalyzer>("""
            using System;

            class C
            {
                int M<T>(T value)
                {
                    return {|E128400:value switch
                    {
                        Enum enumeration => 1,
                        _ => 0
                    }|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenUnconstrainedSwitchStatementTestsValueType()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericSwitchBoxingAnalyzer>("""
            class C
            {
                int M<T>(T value)
                {
                    {|E128400:switch (value)
                    {
                        case int number:
                            return number;
                        default:
                            return 0;
                    }|}
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenStructConstraintStillAllowsEnumAndNullable()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericSwitchBoxingAnalyzer>("""
            class C
            {
                int M<T>(T value) where T : struct
                {
                    return {|E128400:value switch
                    {
                        int number => number,
                        _ => 0
                    }|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTypeParameterIsReferenceConstrained()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericSwitchBoxingAnalyzer>("""
            class C
            {
                int M<T>(T value) where T : class
                {
                    return value switch
                    {
                        string => 1,
                        _ => 0
                    };
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSwitchIsOnObject()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericSwitchBoxingAnalyzer>("""
            class C
            {
                int M(object value)
                {
                    return value switch
                    {
                        int number => number,
                        _ => 0
                    };
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenGenericSwitchHasOnlyCatchAllArms()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericSwitchBoxingAnalyzer>("""
            class C
            {
                int M<T>(T value)
                {
                    return value switch
                    {
                        null => 0,
                        _ => 1
                    };
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenGenericSwitchTestsTheTypeParameterItself()
    {
        return AnalyzerTestRunner.VerifyAsync<GenericSwitchBoxingAnalyzer>("""
            class C
            {
                int M<T>(T value)
                {
                    return value switch
                    {
                        T other => 1,
                        _ => 0
                    };
                }
            }
            """);
    }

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
