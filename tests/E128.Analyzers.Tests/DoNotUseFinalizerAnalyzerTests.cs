using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DoNotUseFinalizerAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<DoNotUseFinalizerAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheFinalizerHasABody()
    {
        return VerifyAsync("""
                           using System;

                           sealed class C
                           {
                               ~{|E128357:C|}()
                               {
                                   Console.WriteLine();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheFinalizerHasAnExpressionBody()
    {
        return VerifyAsync("""
                           using System;

                           sealed class C
                           {
                               ~{|E128357:C|}() => Console.WriteLine();
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheFinalizerIsEmpty()
    {
        return VerifyAsync("""
                           sealed class C
                           {
                               ~C()
                               {
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheFinalizerOnlyCallsAConditionalMethod()
    {
        return VerifyAsync("""
                           using System.Diagnostics;

                           sealed class C
                           {
                               ~C()
                               {
                                   Debug.WriteLine("finalizing");
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheTypeDeclaresNoFinalizer()
    {
        return VerifyAsync("""
                           using System;

                           sealed class C : IDisposable
                           {
                               public void Dispose()
                               {
                               }
                           }
                           """);
    }
}
