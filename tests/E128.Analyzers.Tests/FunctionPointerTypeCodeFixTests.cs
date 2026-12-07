using System.Threading.Tasks;
using E128.Analyzers.Unsafe;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class FunctionPointerTypeCodeFixTests
{
    private static CodeFixTestOptions Options => new() { AllowUnsafe = true };

    private static Task RunAsync(string code, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<FunctionPointerTypeAnalyzer, FunctionPointerTypeCodeFixProvider>(
            code,
            fixedCode,
            options: Options);
    }

    private static Task NoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<FunctionPointerTypeAnalyzer, FunctionPointerTypeCodeFixProvider>(
            code,
            Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RewritesALocalThatIsOnlyInvoked()
    {
        return RunAsync(
            """
            unsafe class C
            {
                static int Twice(int value) => value * 2;

                static int M()
                {
                    {|E128200:delegate*<int, int>|} f = &Twice;
                    return f(3);
                }
            }
            """,
            """
            using System;

            unsafe class C
            {
                static int Twice(int value) => value * 2;

                static int M()
                {
                    Func<int, int> f = Twice;
                    return f(3);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RewritesAVoidReturnToAction()
    {
        return RunAsync(
            """
            unsafe class C
            {
                static void Report(int value) { }

                static void M()
                {
                    {|E128200:delegate*<int, void>|} f = &Report;
                    f(3);
                }
            }
            """,
            """
            using System;

            unsafe class C
            {
                static void Report(int value) { }

                static void M()
                {
                    Action<int> f = Report;
                    f(3);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RewritesANoParameterReturnToFunc()
    {
        return RunAsync(
            """
            unsafe class C
            {
                static int Answer() => 42;

                static int M()
                {
                    {|E128200:delegate*<int>|} f = &Answer;
                    return f();
                }
            }
            """,
            """
            using System;

            unsafe class C
            {
                static int Answer() => 42;

                static int M()
                {
                    Func<int> f = Answer;
                    return f();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheLocalEscapesToAnUntypedPointer()
    {
        return NoFixAsync(
            """
            unsafe class C
            {
                static int Twice(int value) => value * 2;

                static int M()
                {
                    {|E128200:delegate*<int, int>|} f = &Twice;
                    void* raw = f;
                    _ = raw;
                    return 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheLocalIsStoredInAField()
    {
        return NoFixAsync(
            """
            unsafe class C
            {
                static void* field;

                static int Twice(int value) => value * 2;

                static int M()
                {
                    {|E128200:delegate*<int, int>|} f = &Twice;
                    field = f;
                    return f(2);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheTypeIsAField()
    {
        return NoFixAsync(
            """
            unsafe class C
            {
                {|E128200:delegate*<int, int>|} field;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheTypeIsAParameter()
    {
        return NoFixAsync(
            """
            unsafe class C
            {
                static void M({|E128200:delegate*<int, int>|} f)
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenThePointerUsesAnUnmanagedCallingConvention()
    {
        return NoFixAsync(
            """
            unsafe class C
            {
                static void M()
                {
                    {|E128200:delegate* unmanaged[Cdecl]<int, int>|} f = null;
                    _ = f;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAParameterCarriesARefModifier()
    {
        return NoFixAsync(
            """
            unsafe class C
            {
                static void Report(ref int value) { }

                static void M()
                {
                    {|E128200:delegate*<ref int, void>|} f = &Report;
                    _ = f;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheInitializerIsNotAMethodGroup()
    {
        return NoFixAsync(
            """
            unsafe class C
            {
                static void M()
                {
                    {|E128200:delegate*<int, int>|} f = null;
                    _ = f;
                }
            }
            """);
    }
}
