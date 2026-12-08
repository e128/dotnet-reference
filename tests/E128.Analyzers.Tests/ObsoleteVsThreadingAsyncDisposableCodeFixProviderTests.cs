using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ObsoleteVsThreadingAsyncDisposableCodeFixProviderTests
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
        using VsThreadingAsyncDisposable = Microsoft.VisualStudio.Threading.IAsyncDisposable;
        """;

    private static CodeFixTestOptions StubOptions => new() { Sources = [VsThreadingStub] };

    private static Task VerifyFixAsync(string body, string fixedBody)
    {
        return CodeFixTestRunner.RunAsync<ObsoleteVsThreadingAsyncDisposableAnalyzer, ObsoleteVsThreadingAsyncDisposableCodeFixProvider>(
            Preamble + "\n\n" + body,
            Preamble + "\n\n" + fixedBody,
            options: StubOptions);
    }

    private static Task VerifyNoFixAsync(string body)
    {
        return CodeFixTestRunner.NoFixAsync<ObsoleteVsThreadingAsyncDisposableAnalyzer, ObsoleteVsThreadingAsyncDisposableCodeFixProvider>(
            Preamble + "\n\n" + body,
            StubOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AddsBclInterfaceAndForwardingMember_ForClass()
    {
        return VerifyFixAsync(
            """
            class Test : {|E128319:VsThreadingAsyncDisposable|}
            {
                public async Task DisposeAsync()
                {
                    await Task.Yield();
                }
            }
            """,
            """
            class Test : VsThreadingAsyncDisposable, IAsyncDisposable
            {
                public async Task DisposeAsync()
                {
                    await Task.Yield();
                }

                ValueTask IAsyncDisposable.DisposeAsync()
                {
                    return new ValueTask(DisposeAsync());
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AddsBclInterfaceAfterBaseClass()
    {
        return VerifyFixAsync(
            """
            class Test : object, {|E128319:VsThreadingAsyncDisposable|}
            {
                public async Task DisposeAsync()
                {
                    await Task.Yield();
                }
            }
            """,
            """
            class Test : object, VsThreadingAsyncDisposable, IAsyncDisposable
            {
                public async Task DisposeAsync()
                {
                    await Task.Yield();
                }

                ValueTask IAsyncDisposable.DisposeAsync()
                {
                    return new ValueTask(DisposeAsync());
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AddsBclInterfaceAndForwardingMember_ForStruct()
    {
        return VerifyFixAsync(
            """
            struct Test : {|E128319:VsThreadingAsyncDisposable|}
            {
                public async Task DisposeAsync()
                {
                    await Task.Yield();
                }
            }
            """,
            """
            struct Test : VsThreadingAsyncDisposable, IAsyncDisposable
            {
                public async Task DisposeAsync()
                {
                    await Task.Yield();
                }

                ValueTask IAsyncDisposable.DisposeAsync()
                {
                    return new ValueTask(DisposeAsync());
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForInterface()
    {
        return VerifyNoFixAsync(
            """
            interface Test : {|E128319:VsThreadingAsyncDisposable|}
            {
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenImplementationIsExplicit()
    {
        return VerifyNoFixAsync(
            """
            class Test : {|E128319:VsThreadingAsyncDisposable|}
            {
                Task Microsoft.VisualStudio.Threading.IAsyncDisposable.DisposeAsync() => Task.CompletedTask;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenImplementationIsInherited()
    {
        return VerifyNoFixAsync(
            """
            class Base
            {
                public Task DisposeAsync() => Task.CompletedTask;
            }

            class Test : Base, {|E128319:VsThreadingAsyncDisposable|}
            {
                public int Value;
            }
            """);
    }
}
