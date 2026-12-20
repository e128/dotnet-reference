using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class StringFormatToInterpolationArgumentShapeTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<StringFormatToInterpolationAnalyzer, StringFormatToInterpolationCodeFixProvider>(
            source,
            fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_RewritesAFormatHeldInAConstantField()
    {
        return VerifyFixAsync(
            """
            class C
            {
                const string Template = "value {0}";

                void M(int n)
                {
                    var s = {|E128015:string.Format(Template, n)|};
                }
            }
            """,
            """
            class C
            {
                const string Template = "value {0}";

                void M(int n)
                {
                    var s = $"value {n}";
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_RepeatsAnArgumentUsedByTwoPlaceholders()
    {
        return VerifyFixAsync(
            """
            class C
            {
                void M(int n, string name)
                {
                    var s = {|E128015:string.Format("{0}-{1}-{0}", n, name)|};
                }
            }
            """,
            """
            class C
            {
                void M(int n, string name)
                {
                    var s = $"{n}-{name}-{n}";
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_KeepsTheProviderAndTheFormatSpecifier()
    {
        return VerifyFixAsync(
            """
            using System.Globalization;
            class C
            {
                void M(double price)
                {
                    var s = {|E128015:string.Format(CultureInfo.InvariantCulture, "Price {0:N2}", price)|};
                }
            }
            """,
            """
            using System.Globalization;
            class C
            {
                void M(double price)
                {
                    var s = string.Create(CultureInfo.InvariantCulture, $"Price {price:N2}");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_RewritesFormat_WhenItIsAnArgumentOfAnotherCall()
    {
        return VerifyFixAsync(
            """
            using System;
            class C
            {
                void M(int n)
                {
                    Console.WriteLine({|E128015:string.Format("value {0}", n)|});
                }
            }
            """,
            """
            using System;
            class C
            {
                void M(int n)
                {
                    Console.WriteLine($"value {n}");
                }
            }
            """);
    }
}
