using System.Threading.Tasks;
using E128.Analyzers.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SwallowedAssertionCodeFixTests
{
    // The analyzer finds Xunit.Assert by metadata name, so a source stub keeps
    // the snippet warning-free. The real xunit packages bind an older
    // System.Runtime and raise CS1701 on every run.
    private const string XunitStub = """
        namespace Xunit
        {
            internal sealed class FactAttribute : System.Attribute { }

            internal static class Assert
            {
                internal static void True(bool condition) { }

                internal static void Equal<T>(T expected, T actual) { }
            }
        }
        """;

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<SwallowedAssertionAnalyzer, SwallowedAssertionCodeFixProvider>(
            WithStub(source),
            WithStub(fixedCode),
            options: CodeFixTestRunner.StrictWarnings);
    }

    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<SwallowedAssertionAnalyzer, SwallowedAssertionCodeFixProvider>(
            WithStub(source),
            options: CodeFixTestRunner.StrictWarnings);
    }

    private static string WithStub(string source)
    {
        // The snippet is synthetic, so it carries no XML documentation.
        return "#pragma warning disable CS1591\n" + source + "\n\n" + XunitStub;
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UnwrapsBareEmptyCatch()
    {
        return VerifyFixAsync(
            """
            using Xunit;
            public class T
            {
                [Fact]
                public void A()
                {
                    try
                    {
                        Assert.True(true);
                    }
                    {|E128172:catch|}
                    {
                    }
                }
            }
            """,
            """
            using Xunit;
            public class T
            {
                [Fact]
                public void A()
                {
                    Assert.True(true);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UnwrapsTypedEmptyCatch()
    {
        return VerifyFixAsync(
            """
            using System;
            using Xunit;
            public class T
            {
                [Fact]
                public void A()
                {
                    try
                    {
                        Assert.Equal(1, 2);
                    }
                    {|E128172:catch|} (Exception)
                    {
                    }
                }
            }
            """,
            """
            using System;
            using Xunit;
            public class T
            {
                [Fact]
                public void A()
                {
                    Assert.Equal(1, 2);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_DropsOnlyTheReportedClause()
    {
        return VerifyFixAsync(
            """
            using System;
            using Xunit;
            public class T
            {
                [Fact]
                public void A()
                {
                    try
                    {
                        Assert.True(true);
                    }
                    catch (InvalidOperationException)
                    {
                    }
                    {|E128172:catch|} (Exception)
                    {
                    }
                }
            }
            """,
            """
            using System;
            using Xunit;
            public class T
            {
                [Fact]
                public void A()
                {
                    try
                    {
                        Assert.True(true);
                    }
                    catch (InvalidOperationException)
                    {
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AllUnwrapsTwoTriesInOneMember()
    {
        return VerifyFixAsync(
            """
            using System;
            using Xunit;
            public class T
            {
                [Fact]
                public void A()
                {
                    try
                    {
                        Assert.True(true);
                    }
                    {|E128172:catch|} (Exception)
                    {
                    }

                    try
                    {
                        Assert.Equal(1, 2);
                    }
                    {|E128172:catch|} (Exception)
                    {
                    }
                }
            }
            """,
            """
            using System;
            using Xunit;
            public class T
            {
                [Fact]
                public void A()
                {
                    Assert.True(true);
                    Assert.Equal(1, 2);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_LiftsATryLocal_WhenNoNameCollides()
    {
        return VerifyFixAsync(
            """
            using System;
            using Xunit;
            public class T
            {
                [Fact]
                public void A()
                {
                    try
                    {
                        var r = 1;
                        Assert.Equal(1, r);
                    }
                    {|E128172:catch|} (Exception)
                    {
                    }
                }
            }
            """,
            """
            using System;
            using Xunit;
            public class T
            {
                [Fact]
                public void A()
                {
                    var r = 1;
                    Assert.Equal(1, r);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenSiblingTriesDeclareTheSameLocal()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using Xunit;
            public class T
            {
                [Fact]
                public void A()
                {
                    try
                    {
                        var r = 1;
                        Assert.Equal(1, r);
                    }
                    {|E128172:catch|} (Exception)
                    {
                    }

                    try
                    {
                        var r = 2;
                        Assert.Equal(2, r);
                    }
                    {|E128172:catch|} (Exception)
                    {
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenSiblingTriesDeclareTheSameOutVariable()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using Xunit;
            public class T
            {
                [Fact]
                public void A()
                {
                    try
                    {
                        _ = int.TryParse("1", out var n);
                        Assert.Equal(1, n);
                    }
                    {|E128172:catch|} (Exception)
                    {
                    }

                    try
                    {
                        _ = int.TryParse("2", out var n);
                        Assert.Equal(2, n);
                    }
                    {|E128172:catch|} (Exception)
                    {
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenALaterLambdaReusesTheLiftedName()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using Xunit;
            public class T
            {
                [Fact]
                public void A()
                {
                    try
                    {
                        var r = 1;
                        Assert.Equal(1, r);
                    }
                    {|E128172:catch|} (Exception)
                    {
                    }

                    Func<int, int> twice = r => r * 2;
                    _ = twice(1);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheOnlyCatchWrapsABracelessMultiStatementTry()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using Xunit;
            public class T
            {
                [Fact]
                public void A(bool ready)
                {
                    while (ready)
                        try
                        {
                            Assert.True(true);
                            _ = ready;
                        }
                        {|E128172:catch|} (Exception)
                        {
                        }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheCatchHoldsAStatement()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using Xunit;
            public class T
            {
                [Fact]
                public void A()
                {
                    try
                    {
                        Assert.True(true);
                    }
                    {|E128172:catch|} (Exception)
                    {
                        _ = nameof(T);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheCatchHoldsOnlyAComment()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using Xunit;
            public class T
            {
                [Fact]
                public void A()
                {
                    try
                    {
                        Assert.True(true);
                    }
                    {|E128172:catch|} (Exception)
                    {
                        // The swallow waits for the team review.
                    }
                }
            }
            """);
    }
}
