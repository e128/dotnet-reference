using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class VsThreadingAsyncDisposableCheckAnalyzerTests
{
    private const string VsThreadingStub = """
        namespace Microsoft.VisualStudio.Threading
        {
            public interface IAsyncDisposable
            {
                System.Threading.Tasks.Task DisposeAsync();
            }
        }
        """;

    private const string Preamble = """
        using System.Threading.Tasks;
        using BclAsyncDisposable = System.IAsyncDisposable;
        using VsThreadingAsyncDisposable = Microsoft.VisualStudio.Threading.IAsyncDisposable;
        """;

    private static AnalyzerTestOptions StubOptions => new() { Sources = [VsThreadingStub] };

    private static Task VerifyAsync(string body, AnalyzerTestOptions? options = null)
    {
        return AnalyzerTestRunner.VerifyAsync<VsThreadingAsyncDisposableCheckAnalyzer>(
            Preamble + "\n\n" + body,
            options: options ?? StubOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOnlyTheVsThreadingTypeIsCheckedWithIs()
    {
        return VerifyAsync("""
            class Test
            {
                async Task CheckAndDispose(object o)
                {
                    if ({|E128320:o is VsThreadingAsyncDisposable|})
                    {
                        await ({|E128320:(VsThreadingAsyncDisposable)o|}).DisposeAsync();
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOnlyTheVsThreadingTypeIsCheckedWithIsPattern()
    {
        return VerifyAsync("""
            class Test
            {
                async Task CheckAndDispose(object o)
                {
                    if ({|E128320:o is VsThreadingAsyncDisposable vs|})
                    {
                        await vs.DisposeAsync();
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOnlyTheVsThreadingTypeIsCheckedWithAs()
    {
        return VerifyAsync("""
            class Test
            {
                async Task CheckAndDispose(object o)
                {
                    await (({|E128320:o as VsThreadingAsyncDisposable|})?.DisposeAsync() ?? Task.CompletedTask);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSwitchCaseChecksOnlyTheVsThreadingType()
    {
        return VerifyAsync("""
            class Test
            {
                async Task CheckAndDispose(object o)
                {
                    switch (o)
                    {
                        case {|E128320:VsThreadingAsyncDisposable vs|}:
                            await vs.DisposeAsync();
                            break;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_OnlyInTheMemberThatLacksTheBclCheck()
    {
        return VerifyAsync("""
            class Test
            {
                async Task First(object o)
                {
                    if ({|E128320:o is VsThreadingAsyncDisposable vs|})
                    {
                        await vs.DisposeAsync();
                    }
                }

                async Task Second(object o)
                {
                    if (o is BclAsyncDisposable bcl)
                    {
                        await bcl.DisposeAsync();
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBothTypesAreCheckedWithIsPattern()
    {
        return VerifyAsync("""
            class Test
            {
                async Task CheckAndDispose(object o)
                {
                    if (o is BclAsyncDisposable bcl)
                    {
                        await bcl.DisposeAsync();
                    }
                    else if (o is VsThreadingAsyncDisposable vs)
                    {
                        await vs.DisposeAsync();
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBothTypesAreCheckedWithIsAndCast()
    {
        return VerifyAsync("""
            class Test
            {
                async Task CheckAndDispose(object o)
                {
                    if (o is BclAsyncDisposable)
                    {
                        await ((BclAsyncDisposable)o).DisposeAsync();
                    }
                    else if (o is VsThreadingAsyncDisposable)
                    {
                        await ((VsThreadingAsyncDisposable)o).DisposeAsync();
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBothTypesAreCheckedWithAs()
    {
        return VerifyAsync("""
            class Test
            {
                async Task CheckAndDispose(object o)
                {
                    await ((o as BclAsyncDisposable)?.DisposeAsync() ?? default);
                    await ((o as VsThreadingAsyncDisposable)?.DisposeAsync() ?? Task.CompletedTask);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenOnlyTheBclTypeIsChecked()
    {
        return VerifyAsync("""
            class Test
            {
                async Task CheckAndDispose(object o)
                {
                    if (o is BclAsyncDisposable bcl)
                    {
                        await bcl.DisposeAsync();
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnImplicitConversionUsesTheVsThreadingType()
    {
        return VerifyAsync("""
            class Test
            {
                async Task Dispose(VsThreadingAsyncDisposable disposable)
                {
                    await disposable.DisposeAsync();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCompilationLacksTheBclInterface()
    {
        return AnalyzerTestRunner.VerifyAsync<VsThreadingAsyncDisposableCheckAnalyzer>(
            """
            using System.Threading.Tasks;

            class Test
            {
                async Task CheckAndDispose(object o)
                {
                    if (o is Microsoft.VisualStudio.Threading.IAsyncDisposable vs)
                    {
                        await vs.DisposeAsync();
                    }
                }
            }
            """,
            options: new AnalyzerTestOptions
            {
                Sources = [VsThreadingStub],
                References = ReferenceAssemblies.NetStandard.NetStandard20
            });
    }
}
