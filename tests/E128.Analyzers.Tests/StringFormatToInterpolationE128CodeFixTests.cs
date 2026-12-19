using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class StringFormatToInterpolationE128CodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<StringFormatToInterpolationAnalyzer, StringFormatToInterpolationCodeFixProvider>(source, fixedCode);
    }

    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<StringFormatToInterpolationAnalyzer, StringFormatToInterpolationCodeFixProvider>(source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StringFormat_SingleArg_RewrittenToInterpolation()
    {
        return VerifyFixAsync(
            """
            using System;
            class C
            {
                void M()
                {
                    var name = "world";
                    var s = {|E128015:string.Format("Hello {0}", name)|};
                }
            }
            """,
            """
            using System;
            class C
            {
                void M()
                {
                    var name = "world";
                    var s = $"Hello {name}";
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StringFormat_MultipleArgs_RewrittenToInterpolation()
    {
        return VerifyFixAsync(
            """
            using System;
            class C
            {
                void M()
                {
                    var a = "foo";
                    var b = 42;
                    var s = {|E128015:string.Format("{0} is {1}", a, b)|};
                }
            }
            """,
            """
            using System;
            class C
            {
                void M()
                {
                    var a = "foo";
                    var b = 42;
                    var s = $"{a} is {b}";
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StringFormat_EscapesInTheLiteralText_StayEscaped()
    {
        // The format string holds the runtime value. A raw line break breaks the emitted literal.
        return VerifyFixAsync(
            """
            using System;
            class C
            {
                void M()
                {
                    var name = "world";
                    var s = {|E128015:string.Format("Hello {0}\n", name)|};
                }
            }
            """,
            """
            using System;
            class C
            {
                void M()
                {
                    var name = "world";
                    var s = $"Hello {name}\n";
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StringFormat_EscapedBraces_StayLiteral()
    {
        return VerifyFixAsync(
            """
            class C
            {
                void M(int n)
                {
                    var s = {|E128015:string.Format("{{x}} {0}", n)|};
                }
            }
            """,
            """
            class C
            {
                void M(int n)
                {
                    var s = $"{{x}} {n}";
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StringFormat_EscapedBracesBesidePlaceholder_StayLiteral()
    {
        return VerifyFixAsync(
            """
            class C
            {
                void M(int n)
                {
                    var s = {|E128015:string.Format("{{{0}}} {{ {0} }}", n)|};
                }
            }
            """,
            """
            class C
            {
                void M(int n)
                {
                    var s = $"{{{n}}} {{ {n} }}";
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StringFormat_WithProvider_PreservesProviderThroughStringCreate()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Globalization;
            class C
            {
                void M()
                {
                    var n = 42;
                    var s = {|E128015:string.Format(CultureInfo.InvariantCulture, "Value: {0}", n)|};
                }
            }
            """,
            """
            using System;
            using System.Globalization;
            class C
            {
                void M()
                {
                    var n = 42;
                    var s = string.Create(CultureInfo.InvariantCulture, $"Value: {n}");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StringFormat_UnmatchedBrace_NoFixOffered()
    {
        // An unmatched brace cannot be reproduced in an interpolated string, so the fix declines
        // instead of looping on the same position.
        return VerifyNoFixAsync(
            """
            using System;
            class C
            {
                void M()
                {
                    var name = "world";
                    var s = {|E128015:string.Format("{0}}", name)|};
                }
            }
            """);
    }
}
