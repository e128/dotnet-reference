using System.Threading.Tasks;
using E128.Analyzers.Unsafe;
using Microsoft.CodeAnalysis;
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
                [System.Runtime.InteropServices.UnmanagedCallersOnly(
                    CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) })]
                static int Twice(int value) => value * 2;

                static int M()
                {
                    {|E128200:delegate* unmanaged[Cdecl]<int, int>|} f = &Twice;
                    return f(3);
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
                    var value = 0;
                    {|E128200:delegate*<ref int, void>|} f = &Report;
                    f(ref value);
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
                static int M()
                {
                    {|E128200:delegate*<int, int>|} f = null;
                    return f(2);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RewritesABareNoParameterVoidPointerToAction()
    {
        return RunAsync(
            """
            unsafe class C
            {
                static void Ping() { }

                static void M()
                {
                    {|E128200:delegate*<void>|} f = &Ping;
                    f();
                }
            }
            """,
            """
            using System;

            unsafe class C
            {
                static void Ping() { }

                static void M()
                {
                    Action f = Ping;
                    f();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task KeepsALeadingCommentOnTheDeclaration()
    {
        return RunAsync(
            """
            unsafe class C
            {
                static int Twice(int value) => value * 2;

                static int M()
                {
                    // keep this note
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
                    // keep this note
                    Func<int, int> f = Twice;
                    return f(3);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AddsNoUsingWhenTheFileAlreadyHasOne()
    {
        return RunAsync(
            """
            using System;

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
    public Task AddsNoUsingWhenAGlobalUsingBringsSystemIntoScope()
    {
        return RunAsync(
            """
            global using System;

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
            global using System;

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
    public Task AddsNoTopLevelUsingWhenANamespaceUsingBringsSystemIntoScope()
    {
        return RunAsync(
            """
            namespace N
            {
                using System;

                unsafe class C
                {
                    static int Twice(int value) => value * 2;

                    static int M()
                    {
                        {|E128200:delegate*<int, int>|} f = &Twice;
                        return f(3);
                    }
                }
            }
            """,
            """
            namespace N
            {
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
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAUserTypeNamedFuncCapturesTheDelegateName()
    {
        return NoFixAsync(
            """
            class Func<T, TResult>
            {
            }

            unsafe class C
            {
                static int Twice(int value) => value * 2;

                static int M()
                {
                    {|E128200:delegate*<int, int>|} f = &Twice;
                    return f(3);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAParameterIsAPointerType()
    {
        return NoFixAsync(
            """
            unsafe class C
            {
                static void Take(byte* data) { }

                static void M()
                {
                    {|E128200:delegate*<byte*, void>|} f = &Take;
                    f(null);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheReturnTypeIsAPointerType()
    {
        return NoFixAsync(
            """
            unsafe class C
            {
                static void* Get() => null;

                static void M()
                {
                    {|E128200:delegate*<void*>|} f = &Get;
                    _ = f();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAParameterIsAFunctionPointerType()
    {
        return NoFixAsync(
            """
            unsafe class C
            {
                static void Take({|E128200:delegate*<void>|} callback) { }

                static void M()
                {
                    {|E128200:delegate*<{|E128200:delegate*<void>|}, void>|} f = &Take;
                    f(null);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenThePointerHasMoreThanSixteenParameters()
    {
        return NoFixAsync(
            """
            unsafe class C
            {
                static void Take(
                    int a, int b, int c, int d, int e, int f, int g, int h, int i,
                    int j, int k, int l, int m, int n, int o, int p, int q)
                {
                }

                static void M()
                {
                    {|E128200:delegate*<int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, void>|} f = &Take;
                    f(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAParameterIsARefStruct()
    {
        return NoFixAsync(
            """
            ref struct R
            {
            }

            unsafe class C
            {
                static void Take(R value) { }

                static void M()
                {
                    {|E128200:delegate*<R, void>|} f = &Take;
                    f(default);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheDeclarationHasMoreThanOneDeclarator()
    {
        return NoFixAsync(
            """
            unsafe class C
            {
                static int Twice(int value) => value * 2;

                static int M()
                {
                    {|E128200:delegate*<int, int>|} f = &Twice, g = &Twice;
                    return f(1) + g(2);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenALambdaCapturesTheLocal()
    {
        return NoFixAsync(
            """
            unsafe class C
            {
                static int Twice(int value) => value * 2;

                static int M()
                {
                    {|E128200:delegate*<int, int>|} f = &Twice;
                    System.Func<int> call = () => f(1);
                    return call();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheOperandIsAGenericMethodGroup()
    {
        return NoFixAsync(
            """
            unsafe class C
            {
                static T Same<T>(T value) => value;

                static int M()
                {
                    {|E128200:delegate*<int, int>|} f = &Same<int>;
                    return f(3);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenATopLevelProgramEscapesThePointer()
    {
        return CodeFixTestRunner.NoFixAsync<FunctionPointerTypeAnalyzer, FunctionPointerTypeCodeFixProvider>(
            """
            unsafe
            {
                {|E128200:delegate*<int, int>|} f = &Helper.Twice;
                var before = f(1);
                void* raw = f;
                _ = raw;
                _ = before;
            }

            static class Helper
            {
                internal static int Twice(int value) => value * 2;
            }
            """,
            new CodeFixTestOptions { AllowUnsafe = true, OutputKind = OutputKind.ConsoleApplication });
    }
}
