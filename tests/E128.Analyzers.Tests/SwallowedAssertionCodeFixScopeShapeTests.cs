using System.Threading.Tasks;
using E128.Analyzers.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SwallowedAssertionCodeFixScopeShapeTests
{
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
        return source + "\n\n" + XunitStub;
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UnwrapsATryInsideASwitchSection()
    {
        return VerifyFixAsync(
            """
            using System;
            using Xunit;
            internal class T
            {
                [Fact]
                public void A(int kind)
                {
                    switch (kind)
                    {
                        case 1:
                            try
                            {
                                Assert.True(true);
                            }
                            {|E128172:catch|} (Exception)
                            {
                            }
                            break;
                    }
                }
            }
            """,
            """
            using System;
            using Xunit;
            internal class T
            {
                [Fact]
                public void A(int kind)
                {
                    switch (kind)
                    {
                        case 1:
                            Assert.True(true);
                            break;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTriesInSeparateSwitchSectionsDeclareTheSameLocal()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using Xunit;
            internal class T
            {
                [Fact]
                public void A(int kind)
                {
                    switch (kind)
                    {
                        case 1:
                            try
                            {
                                var r = 1;
                                Assert.Equal(1, r);
                            }
                            {|E128172:catch|} (Exception)
                            {
                            }
                            break;
                        case 2:
                            try
                            {
                                var r = 2;
                                Assert.Equal(2, r);
                            }
                            {|E128172:catch|} (Exception)
                            {
                            }
                            break;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenSiblingTriesDeclareTheSameLocalFunction()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using Xunit;
            internal class T
            {
                [Fact]
                public void A()
                {
                    try
                    {
                        int Local() => 1;
                        Assert.Equal(1, Local());
                    }
                    {|E128172:catch|} (Exception)
                    {
                    }

                    try
                    {
                        int Local() => 2;
                        Assert.Equal(2, Local());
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
    public Task NoFix_WhenAReturnedOutVariableCollidesWithASiblingLocal()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using Xunit;
            internal class T
            {
                [Fact]
                public bool A()
                {
                    try
                    {
                        Assert.True(true);
                        return int.TryParse("1", out var n) && n > 0;
                    }
                    {|E128172:catch|} (Exception)
                    {
                    }

                    try
                    {
                        var n = 2;
                        Assert.Equal(2, n);
                    }
                    {|E128172:catch|} (Exception)
                    {
                    }

                    return true;
                }
            }
            """);
    }


    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UnwrapsATryHoldingALambdaAndACompoundStatement()
    {
        return VerifyFixAsync(
            """
            using System;
            using Xunit;
            internal class T
            {
                [Fact]
                public void A()
                {
                    try
                    {
                        Func<int> one = () => 1;
                        if (one() > 0)
                        {
                            Assert.True(true);
                        }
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
            internal class T
            {
                [Fact]
                public void A()
                {
                    Func<int> one = () => 1;
                    if (one() > 0)
                    {
                        Assert.True(true);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UnwrapsATryThatEndsWithAThrow()
    {
        return VerifyFixAsync(
            """
            using System;
            using Xunit;
            internal class T
            {
                [Fact]
                public void A(bool flag)
                {
                    if (flag)
                    {
                        try
                        {
                            Assert.True(true);
                            throw new InvalidOperationException();
                        }
                        {|E128172:catch|} (Exception)
                        {
                        }
                    }
                    Assert.True(true);
                }
            }
            """,
            """
            using System;
            using Xunit;
            internal class T
            {
                [Fact]
                public void A(bool flag)
                {
                    if (flag)
                    {
                        Assert.True(true);
                        throw new InvalidOperationException();
                    }
                    Assert.True(true);
                }
            }
            """);
    }
}
