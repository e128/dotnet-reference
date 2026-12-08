using System.Threading.Tasks;
using E128.Analyzers.Style;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class AsyncMethodSuffixCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<AsyncMethodSuffixAnalyzer, AsyncMethodSuffixCodeFixProvider>(source, fixedCode);
    }

    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<AsyncMethodSuffixAnalyzer, AsyncMethodSuffixCodeFixProvider>(source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AddsSuffixToPrivateMethodAndItsCallers()
    {
        return VerifyFixAsync(
            """
            using System.Threading.Tasks;

            class C
            {
                private Task {|E128300:Load|}() => Task.CompletedTask;

                public async Task RunAsync()
                {
                    await Load();
                }
            }
            """,
            """
            using System.Threading.Tasks;

            class C
            {
                private Task LoadAsync() => Task.CompletedTask;

                public async Task RunAsync()
                {
                    await LoadAsync();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_RemovesSuffixFromPrivateNonAwaitableMethodAndItsCallers()
    {
        return VerifyFixAsync(
            """
            class C
            {
                private bool {|E128300:CheckAsync|}() => true;

                public bool Run() => CheckAsync();
            }
            """,
            """
            class C
            {
                private bool Check() => true;

                public bool Run() => Check();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_RenamesOverloadWhenSignaturesStayDistinct()
    {
        return VerifyFixAsync(
            """
            using System.Threading.Tasks;

            class C
            {
                private Task {|E128300:Load|}(int id) => Task.CompletedTask;

                private Task LoadAsync(string name) => Task.CompletedTask;

                public async Task RunAsync()
                {
                    await Load(1);
                    await LoadAsync("a");
                }
            }
            """,
            """
            using System.Threading.Tasks;

            class C
            {
                private Task LoadAsync(int id) => Task.CompletedTask;

                private Task LoadAsync(string name) => Task.CompletedTask;

                public async Task RunAsync()
                {
                    await LoadAsync(1);
                    await LoadAsync("a");
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMethodIsPublic()
    {
        return VerifyNoFixAsync(
            """
            using System.Threading.Tasks;

            public class C
            {
                public Task {|E128300:Load|}() => Task.CompletedTask;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMethodIsInternal()
    {
        return VerifyNoFixAsync(
            """
            using System.Threading.Tasks;

            class C
            {
                internal Task {|E128300:Load|}() => Task.CompletedTask;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMethodIsProtected()
    {
        return VerifyNoFixAsync(
            """
            using System.Threading.Tasks;

            class C
            {
                protected Task {|E128300:Load|}() => Task.CompletedTask;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenInterfaceDeclaresTheMethod()
    {
        return VerifyNoFixAsync(
            """
            using System.Threading.Tasks;

            interface IService
            {
                Task {|E128300:Load|}();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenNewNameCollidesWithAnExistingSignature()
    {
        return VerifyNoFixAsync(
            """
            using System.Threading.Tasks;

            class C
            {
                private Task {|E128300:Load|}() => Task.CompletedTask;

                private Task LoadAsync() => Task.CompletedTask;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenNewNameCollidesWithANonMethodMember()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                private bool {|E128300:CheckAsync|}() => true;

                private int Check;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMethodIsPartial()
    {
        return VerifyNoFixAsync(
            """
            using System.Threading.Tasks;

            partial class C
            {
                private partial Task {|E128300:Load|}();
            }

            partial class C
            {
                private partial Task Load() => Task.CompletedTask;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMethodIsLocalFunction()
    {
        return VerifyNoFixAsync(
            """
            using System.Threading.Tasks;

            class C
            {
                void Run()
                {
                    Task {|E128300:load|}() => Task.CompletedTask;
                    _ = load();
                }
            }
            """);
    }
}
