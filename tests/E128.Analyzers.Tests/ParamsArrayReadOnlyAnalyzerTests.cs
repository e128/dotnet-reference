using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ParamsArrayReadOnlyAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAPrivateMethodOnlyReadsTheArray()
    {
        return AnalyzerTestRunner.VerifyAsync<ParamsArrayReadOnlyAnalyzer>("""
                           class C
                           {
                               private void M({|E128340:params int[] values|})
                               {
                                   foreach (var value in values)
                                   {
                                       _ = value;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheMethodIsPublic()
    {
        return AnalyzerTestRunner.VerifyAsync<ParamsArrayReadOnlyAnalyzer>("""
                           class C
                           {
                               public void M(params int[] values)
                               {
                                   _ = values.Length;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBodyWritesAnElement()
    {
        return AnalyzerTestRunner.VerifyAsync<ParamsArrayReadOnlyAnalyzer>("""
                           class C
                           {
                               private void M(params int[] values)
                               {
                                   values[0] = 1;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheArrayIsReturned()
    {
        return AnalyzerTestRunner.VerifyAsync<ParamsArrayReadOnlyAnalyzer>("""
                           class C
                           {
                               private int[] M(params int[] values)
                               {
                                   return values;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheMethodIsAsync()
    {
        return AnalyzerTestRunner.VerifyAsync<ParamsArrayReadOnlyAnalyzer>("""
                           using System.Threading.Tasks;

                           class C
                           {
                               private async Task M(params int[] values)
                               {
                                   await Task.Yield();
                                   _ = values.Length;
                               }
                           }
                           """);
    }
}
