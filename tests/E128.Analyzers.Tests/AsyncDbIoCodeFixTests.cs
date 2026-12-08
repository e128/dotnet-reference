using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class AsyncDbIoCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<AsyncDbIoAnalyzer, AsyncDbIoCodeFixProvider>(
            TestStubs.AsyncDbIoFakeConnection + "\n" + source,
            TestStubs.AsyncDbIoFakeConnectionWithTaskUsing + "\n" + fixedCode,
            markupOptions: MarkupOptions.UseFirstDescriptor,
            options: new CodeFixTestOptions { FixAllIterations = 1 });
    }

    /// <summary>
    ///     AC-4: fixing a void sync method promotes it to async Task and awaits the Async sibling.
    /// </summary>
    [Fact]
    [Trait("Category", "CI")]
    public Task AsyncDbIoCodeFix_PromotesVoidMethodToAsyncTask_WhenFixApplied()
    {
        const string source = """
                              class C
                              {
                                  void M(FakeConnection connection)
                                  {
                                      {|E128093:connection.Open()|};
                                  }
                              }
                              """;

        const string fixedCode = """
                                 class C
                                 {
                                     async Task M(FakeConnection connection)
                                     {
                                         await connection.OpenAsync();
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    private static Task VerifyNoFixAsync(string source, CodeFixTestOptions? options = null)
    {
        var withStub = TestStubs.AsyncDbIoFakeConnection + "\n" + source;
        return options is null
            ? CodeFixTestRunner.NoFixAsync<AsyncDbIoAnalyzer, AsyncDbIoCodeFixProvider>(withStub)
            : CodeFixTestRunner.NoFixAsync<AsyncDbIoAnalyzer, AsyncDbIoCodeFixProvider>(withStub, options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenCallSitsInsideLockStatement()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                private readonly object _gate = new();

                void M(FakeConnection connection)
                {
                    lock (_gate)
                    {
                        {|E128093:connection.Open()|};
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenCallSitsInsideUnsafeBlock()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                void M(FakeConnection connection)
                {
                    unsafe
                    {
                        {|E128093:connection.Open()|};
                    }
                }
            }
            """,
            new CodeFixTestOptions { AllowUnsafe = true });
    }
}
