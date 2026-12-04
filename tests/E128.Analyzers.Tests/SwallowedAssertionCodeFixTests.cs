using System.Threading.Tasks;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SwallowedAssertionCodeFixTests
{
    private static readonly ReferenceAssemblies Net100WithXunit = ReferenceAssemblies.Net.Net100
        .AddPackages([
                         new PackageIdentity("xunit.v3.core", "3.2.2"),
                         new PackageIdentity("xunit.v3.assert", "3.2.2")
                     ]);

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<SwallowedAssertionAnalyzer, SwallowedAssertionCodeFixProvider>(source, fixedCode, Net100WithXunit);
    }

    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<SwallowedAssertionAnalyzer, SwallowedAssertionCodeFixProvider>(source, Net100WithXunit);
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
