using System.Threading.Tasks;
using E128.Analyzers.Style;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class MethodTooLongAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenStatementsExceedTheConfiguredLimit()
    {
        return AnalyzerTestRunner.VerifyAsync<MethodTooLongAnalyzer>(
            """
            class C
            {
                void {|E128363:M|}()
                {
                    int a = 0;
                    int b = 1;
                    int c = 2;
                }
            }
            """,
            options: new AnalyzerTestOptions { AnalyzerConfig = ("/.editorconfig", "is_global = true\ne128_max_method_statements = 2") });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLinesExceedTheConfiguredLimit()
    {
        return AnalyzerTestRunner.VerifyAsync<MethodTooLongAnalyzer>(
            """
            class C
            {
                void {|E128363:M|}()
                {
                    int a = 0;
                    int b = 1;
                    int c = 2;
                }
            }
            """,
            options: new AnalyzerTestOptions { AnalyzerConfig = ("/.editorconfig", "is_global = true\ne128_max_method_lines = 2") });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBodyIsUnderBothDefaultLimits()
    {
        return AnalyzerTestRunner.VerifyAsync<MethodTooLongAnalyzer>("""
                           class C
                           {
                               void M()
                               {
                                   int a = 0;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAZeroLimitTurnsTheDimensionOff()
    {
        return AnalyzerTestRunner.VerifyAsync<MethodTooLongAnalyzer>(
            """
            class C
            {
                void M()
                {
                    int a = 0;
                    int b = 1;
                    int c = 2;
                }
            }
            """,
            options: new AnalyzerTestOptions { AnalyzerConfig = ("/.editorconfig", "is_global = true\ne128_max_method_lines = 0\ne128_max_method_statements = 0") });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnAccessorExceedsTheConfiguredLimit()
    {
        return AnalyzerTestRunner.VerifyAsync<MethodTooLongAnalyzer>(
            """
            class C
            {
                int P
                {
                    {|E128363:get|}
                    {
                        int a = 0;
                        return a;
                    }
                }
            }
            """,
            options: new AnalyzerTestOptions { AnalyzerConfig = ("/.editorconfig", "is_global = true\ne128_max_method_statements = 1") });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenALocalFunctionExceedsTheConfiguredLimit()
    {
        return AnalyzerTestRunner.VerifyAsync<MethodTooLongAnalyzer>(
            """
            class C
            {
                void {|E128363:M|}()
                {
                    void {|E128363:Local|}()
                    {
                        int a = 0;
                        int b = 1;
                    }

                    Local();
                }
            }
            """,
            options: new AnalyzerTestOptions { AnalyzerConfig = ("/.editorconfig", "is_global = true\ne128_max_method_statements = 1") });
    }
}
