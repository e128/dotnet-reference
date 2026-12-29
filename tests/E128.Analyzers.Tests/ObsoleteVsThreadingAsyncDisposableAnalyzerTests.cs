using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ObsoleteVsThreadingAsyncDisposableAnalyzerTests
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
        using System;
        using System.Threading.Tasks;
        using BclAsyncDisposable = System.IAsyncDisposable;
        using VsThreadingAsyncDisposable = Microsoft.VisualStudio.Threading.IAsyncDisposable;
        """;

    private static AnalyzerTestOptions StubOptions => new() { Sources = [VsThreadingStub] };

    private static Task VerifyAsync(string body, AnalyzerTestOptions? options = null)
    {
        return AnalyzerTestRunner.VerifyAsync<ObsoleteVsThreadingAsyncDisposableAnalyzer>(
            Preamble + "\n\n" + body,
            options: options ?? StubOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenClassImplementsOnlyVsThreadingType()
    {
        return VerifyAsync("""
            class Test : {|E128319:VsThreadingAsyncDisposable|}
            {
                public async Task DisposeAsync()
                {
                    await Task.Yield();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenClassHasBaseClassToo()
    {
        return VerifyAsync("""
            class Test : object, {|E128319:VsThreadingAsyncDisposable|}
            {
                public async Task DisposeAsync()
                {
                    await Task.Yield();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenBaseTypeIsQualified()
    {
        return VerifyAsync("""
            class Test : {|E128319:Microsoft.VisualStudio.Threading.IAsyncDisposable|}
            {
                public Task DisposeAsync() => Task.CompletedTask;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenStructImplementsOnlyVsThreadingType()
    {
        return VerifyAsync("""
            struct Test : {|E128319:VsThreadingAsyncDisposable|}
            {
                public async Task DisposeAsync()
                {
                    await Task.Yield();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenInterfaceExtendsOnlyVsThreadingType()
    {
        return VerifyAsync("""
            interface Test : {|E128319:VsThreadingAsyncDisposable|}
            {
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPartialClassNamesVsThreadingTypeInOnePart()
    {
        return AnalyzerTestRunner.VerifyAsync<ObsoleteVsThreadingAsyncDisposableAnalyzer>(
            [
                Preamble + "\n\npartial class Test\n{\n}\n",
                Preamble + "\n\npartial class Test : {|E128319:VsThreadingAsyncDisposable|}\n{\n    public Task DisposeAsync() => Task.CompletedTask;\n}\n",
                VsThreadingStub
            ]);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenClassImplementsBoth()
    {
        return VerifyAsync("""
            class Test : BclAsyncDisposable, VsThreadingAsyncDisposable
            {
                Task Microsoft.VisualStudio.Threading.IAsyncDisposable.DisposeAsync()
                {
                    BclAsyncDisposable self = this;
                    return self.DisposeAsync().AsTask();
                }

                ValueTask System.IAsyncDisposable.DisposeAsync() => default;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenClassImplementsOnlyBclType()
    {
        return VerifyAsync("""
            class Test : BclAsyncDisposable
            {
                ValueTask System.IAsyncDisposable.DisposeAsync() => default;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenStructImplementsBoth()
    {
        return VerifyAsync("""
            struct Test : BclAsyncDisposable, VsThreadingAsyncDisposable
            {
                public Task DisposeAsync() => Task.CompletedTask;

                ValueTask BclAsyncDisposable.DisposeAsync() => new ValueTask(DisposeAsync());
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenInterfaceExtendsBoth()
    {
        return VerifyAsync("""
            interface Test : BclAsyncDisposable, VsThreadingAsyncDisposable
            {
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBclInterfaceArrivesAcrossTheTypeHierarchy()
    {
        return VerifyAsync("""
            interface Test1 : BclAsyncDisposable
            {
            }

            interface Test2 : Test1, VsThreadingAsyncDisposable
            {
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBaseClassImplementsBclType()
    {
        return VerifyAsync("""
            class Base : BclAsyncDisposable
            {
                public ValueTask DisposeAsync() => default;
            }

            class Test : Base, VsThreadingAsyncDisposable
            {
                Task Microsoft.VisualStudio.Threading.IAsyncDisposable.DisposeAsync() => Task.CompletedTask;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCompilationLacksTheBclInterface()
    {
        return AnalyzerTestRunner.VerifyAsync<ObsoleteVsThreadingAsyncDisposableAnalyzer>(
            """
            using System.Threading.Tasks;

            class Test : Microsoft.VisualStudio.Threading.IAsyncDisposable
            {
                public Task DisposeAsync() => Task.CompletedTask;
            }
            """,
            options: new AnalyzerTestOptions
            {
                Sources = [VsThreadingStub],
                References = ReferenceAssemblies.NetStandard.NetStandard20
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCompilationLacksTheVsThreadingInterface()
    {
        return AnalyzerTestRunner.VerifyAsync<ObsoleteVsThreadingAsyncDisposableAnalyzer>("""
            using System;
            using System.Threading.Tasks;

            class Test : IAsyncDisposable
            {
                public ValueTask DisposeAsync() => default;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBaseListIsOnAnEnum()
    {
        return AnalyzerTestRunner.VerifyAsync<ObsoleteVsThreadingAsyncDisposableAnalyzer>(
            """
            enum E : int
            {
                A = 0
            }
            """,
            options: StubOptions);
    }
}
