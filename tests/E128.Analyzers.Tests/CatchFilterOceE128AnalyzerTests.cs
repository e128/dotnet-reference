using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CatchFilterOceE128AnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task CatchFilter_MissingOce_FiresE128039()
    {
        return AnalyzerTestRunner.VerifyAsync<CatchFilterOceAnalyzer>("""
                           using System;
                           class C
                           {
                               void M()
                               {
                                   try { }
                                   {|E128039:catch (Exception ex) when (ex is not OutOfMemoryException)|}
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CatchFilter_IncludesOce_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<CatchFilterOceAnalyzer>("""
                           using System;
                           class C
                           {
                               void M()
                               {
                                   try { }
                                   catch (Exception ex) when (ex is not OutOfMemoryException and not OperationCanceledException)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CatchFilter_IncludesTaskCanceledException_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<CatchFilterOceAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;
                           class C
                           {
                               void M()
                               {
                                   try { }
                                   catch (Exception ex) when (ex is not OutOfMemoryException and not TaskCanceledException)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CatchFilter_PrecedingCatchHandlesOce_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<CatchFilterOceAnalyzer>("""
                           using System;
                           class C
                           {
                               void M()
                               {
                                   try { }
                                   catch (OperationCanceledException) { throw; }
                                   catch (Exception ex) when (ex is not OutOfMemoryException)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CatchFilter_NoFilterAtAll_DoesNotFire()
    {
        return AnalyzerTestRunner.VerifyAsync<CatchFilterOceAnalyzer>("""
                           using System;
                           class C
                           {
                               void M()
                               {
                                   try { }
                                   catch (Exception)
                                   {
                                   }
                               }
                           }
                           """);
    }

    private static Task VerifyAsync(string catches)
    {
        return AnalyzerTestRunner.VerifyAsync<CatchFilterOceAnalyzer>(
            "using System;\nusing System.IO;\nusing System.Threading.Tasks;\nclass C\n{\n    void M(bool flag)\n    {\n        try { }\n"
            + catches + "\n    }\n}\n");
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("ex is not OutOfMemoryException and not IOException")]
    [InlineData("ex is not (OutOfMemoryException or IOException)")]
    [InlineData("ex is IOException or not OutOfMemoryException")]
    public Task Reports_ForFiltersThatExcludeTypesWithoutTheCancellationType(string filter)
    {
        return VerifyAsync($$"""
                    {|E128039:catch (Exception ex) when ({{filter}})|}
                    {
                    }
            """);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("ex is IOException or FileNotFoundException")]
    [InlineData("flag")]
    [InlineData("ex.Message.Length > 0")]
    [InlineData("ex is IOException")]
    public Task Silent_ForFiltersThatAreNotExclusionPatterns(string filter)
    {
        return VerifyAsync($$"""
                    catch (Exception ex) when ({{filter}})
                    {
                    }
            """);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("OperationCanceledException")]
    [InlineData("TaskCanceledException")]
    public Task Silent_WhenAnEarlierCatchHandlesCancellation(string handled)
    {
        return VerifyAsync($$"""
                    catch ({{handled}})
                    {
                    }
                    catch (Exception ex) when (ex is not OutOfMemoryException)
                    {
                    }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenEarlierCatchesAreUnrelatedOrFiltered()
    {
        return VerifyAsync("""
                    catch (IOException)
                    {
                    }
                    catch when (flag)
                    {
                    }
                    {|E128039:catch (Exception ex) when (ex is not OutOfMemoryException)|}
                    {
                    }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheFilterNamesATypeThroughANamespaceQualifier()
    {
        return AnalyzerTestRunner.VerifyAsync<CatchFilterOceAnalyzer>(
            """
            using System;
            class C
            {
                void M()
                {
                    try { }
                    {|E128039:catch (Exception ex) when (ex is not System.IO.IOException)|}
                    {
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheFilterQualifiesTheCancellationType()
    {
        return AnalyzerTestRunner.VerifyAsync<CatchFilterOceAnalyzer>(
            """
            using System;
            class C
            {
                void M()
                {
                    try { }
                    catch (Exception ex) when (ex is not System.OperationCanceledException)
                    {
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenASingleNotPatternExcludesAnUnrelatedType()
    {
        return AnalyzerTestRunner.VerifyAsync<CatchFilterOceAnalyzer>(
            """
            using System;
            class C
            {
                void M()
                {
                    try { }
                    {|E128039:catch (Exception ex) when (ex is not OutOfMemoryException)|}
                    {
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenANestedBinaryPatternPrecedesTheNotPattern()
    {
        return AnalyzerTestRunner.VerifyAsync<CatchFilterOceAnalyzer>(
            """
            using System;
            using System.IO;
            class C
            {
                void M()
                {
                    try { }
                    {|E128039:catch (Exception ex) when (ex is IOException or FileNotFoundException or not OutOfMemoryException)|}
                    {
                    }
                }
            }
            """);
    }
}
