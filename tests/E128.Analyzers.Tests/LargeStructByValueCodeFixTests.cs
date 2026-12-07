using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class LargeStructByValueCodeFixTests
{
    private const string Struct = """

                                  readonly struct Big
                                  {
                                      public readonly long A;
                                      public readonly long B;
                                      public readonly long C;
                                      public readonly long D;
                                  }
                                  """;

    private static Task VerifyFixAsync(string source, string fixedCode, CodeFixTestOptions? options = null)
    {
        return CodeFixTestRunner.RunAsync<LargeStructByValueAnalyzer, LargeStructByValueCodeFixProvider>(
            source,
            fixedCode,
            options: options);
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<LargeStructByValueAnalyzer, LargeStructByValueCodeFixProvider>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AddsInToTheParameter()
    {
        return VerifyFixAsync(
            """
            class C
            {
                static void Use({|E128217:Big value|}) { }
            }
            """ + Struct,
            """
            class C
            {
                static void Use(in Big value) { }
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_PassesAFieldByIn()
    {
        return VerifyFixAsync(
            """
            class C
            {
                private static Big _value;

                static void Use({|E128217:Big value|}) { }

                void M() => Use(_value);
            }
            """ + Struct,
            """
            class C
            {
                private static Big _value;

                static void Use(in Big value) { }

                void M() => Use(in _value);
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_LeavesAnExpressionArgumentAlone()
    {
        return VerifyFixAsync(
            """
            class C
            {
                static void Use({|E128217:Big value|}) { }

                static Big Create() => default;

                void M() => Use(Create());
            }
            """ + Struct,
            """
            class C
            {
                static void Use(in Big value) { }

                static Big Create() => default;

                void M() => Use(Create());
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_PassesAnArrayElementByIn()
    {
        return VerifyFixAsync(
            """
            class C
            {
                static void Use({|E128217:Big value|}) { }

                private static readonly Big[] _values = new Big[1];

                void M() => Use(_values[0]);
            }
            """ + Struct,
            """
            class C
            {
                static void Use(in Big value) { }

                private static readonly Big[] _values = new Big[1];

                void M() => Use(in _values[0]);
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AppliesWhenTheOnlyOtherReferenceIsNameof()
    {
        return VerifyFixAsync(
            """
            class C
            {
                static void Use({|E128217:Big value|}) { }

                string M() => nameof(Use);
            }
            """ + Struct,
            """
            class C
            {
                static void Use(in Big value) { }

                string M() => nameof(Use);
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UpdatesTheCallSiteInAnotherDocument()
    {
        return VerifyFixAsync(
            """
            class C
            {
                internal static void Use({|E128217:Big value|}) { }
            }
            """ + Struct,
            """
            class C
            {
                internal static void Use(in Big value) { }
            }
            """ + Struct,
            new CodeFixTestOptions
            {
                Documents =
                [
                    (
                        "Caller.cs",
                        """
                        class D
                        {
                            private static Big _value;

                            void M() => C.Use(_value);
                        }
                        """,
                        """
                        class D
                        {
                            private static Big _value;

                            void M() => C.Use(in _value);
                        }
                        """)
                ]
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_KeepsTheIndentationOfAWrappedParameter()
    {
        return VerifyFixAsync(
            """
            class C
            {
                static void Use(
                    {|E128217:Big value|}) { }
            }
            """ + Struct,
            """
            class C
            {
                static void Use(
                    in Big value) { }
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_IgnoresADocumentationCommentReference()
    {
        return VerifyFixAsync(
            """
            class C
            {
                /// <summary>See <see cref="Use"/>.</summary>
                static void Use({|E128217:Big value|}) { }
            }
            """ + Struct,
            """
            class C
            {
                /// <summary>See <see cref="Use"/>.</summary>
                static void Use(in Big value) { }
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForANullableStruct()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                static void Use({|E128217:Big? value|}) { }
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForAPublicMethod()
    {
        return VerifyNoFixAsync("""
            public class C
            {
                public static void Use({|E128217:Big value|}) { }
            }
            public readonly struct Big
            {
                public readonly long A;
                public readonly long B;
                public readonly long C;
                public readonly long D;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForAMutableStruct()
    {
        return CodeFixTestRunner.NoFixAsync<LargeStructByValueAnalyzer, LargeStructByValueCodeFixProvider>("""
            class C
            {
                static void Use({|E128217:MutableBig value|}) { }
            }
            struct MutableBig
            {
                public long A;
                public long B;
                public long C;
                public long D;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheParameterIsAssigned()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                static void Use({|E128217:Big value|})
                {
                    value = default;
                }
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheParameterIsCaptured()
    {
        return VerifyNoFixAsync(
            """
            using System;
            class C
            {
                static void Use({|E128217:Big value|})
                {
                    Action act = () => Console.WriteLine(value.A);
                }
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForAMethodGroupReference()
    {
        return VerifyNoFixAsync(
            """
            using System;
            class C
            {
                static void Use({|E128217:Big value|}) { }

                private static readonly Action<Big> Call = Use;
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForAVirtualMethod()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                protected virtual void Use({|E128217:Big value|}) { }
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForAConstructor()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                private readonly Big _value;

                public C({|E128217:Big value|})
                {
                    _value = value;
                }
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForAPartialMethod()
    {
        return VerifyNoFixAsync(
            """
            static partial class C
            {
                static partial void Use({|E128217:Big value|});
            }
            """ + Struct);
    }
}
