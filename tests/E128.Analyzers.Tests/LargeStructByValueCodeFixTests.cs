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

                                      public Big(long value)
                                      {
                                          A = value;
                                          B = value;
                                          C = value;
                                          D = value;
                                      }
                                  }
                                  """;

    private const string PublicStruct = """

                                        /// <summary>A large struct with an internal surface.</summary>
                                        public readonly struct Big
                                        {
                                            internal readonly long A;
                                            internal readonly long B;
                                            internal readonly long C;
                                            internal readonly long D;

                                            internal Big(long value)
                                            {
                                                A = value;
                                                B = value;
                                                C = value;
                                                D = value;
                                            }
                                        }
                                        """;

    private const string FriendAssembly = """
                                          [assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Friend")]

                                          """;

    private const string IncrementableStruct = """

                                               readonly struct Big
                                               {
                                                   public readonly long A;
                                                   public readonly long B;
                                                   public readonly long C;
                                                   public readonly long D;

                                                   public Big(long value)
                                                   {
                                                       A = value;
                                                       B = value;
                                                       C = value;
                                                       D = value;
                                                   }

                                                   public static Big operator ++({|E128217:Big value|}) => value;

                                                   public static Big operator --({|E128217:Big value|}) => value;
                                               }
                                               """;

    private static Task VerifyFixAsync(string source, string fixedCode, CodeFixTestOptions? options = null)
    {
        return CodeFixTestRunner.RunAsync<LargeStructByValueAnalyzer, LargeStructByValueCodeFixProvider>(
            source,
            fixedCode,
            options: options ?? CodeFixTestRunner.StrictWarnings);
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<LargeStructByValueAnalyzer, LargeStructByValueCodeFixProvider>(
            code,
            CodeFixTestRunner.StrictWarnings);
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
                private static Big _value = default;

                static void Use({|E128217:Big value|}) { }

                void M() => Use(_value);
            }
            """ + Struct,
            """
            class C
            {
                private static Big _value = default;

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

                static Big Create() { var value = default(Big); return value; }

                void M() => Use(Create());
            }
            """ + Struct,
            """
            class C
            {
                static void Use(in Big value) { }

                static Big Create() { var value = default(Big); return value; }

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
                            private static Big _value = default;

                            void M() => C.Use(_value);
                        }
                        """,
                        """
                        class D
                        {
                            private static Big _value = default;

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
    public Task NoFix_ForANullableStructReturn()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                static Big? _value = default; static {|E128217:Big?|} Get() => _value;
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForAPublicMethod()
    {
        return VerifyNoFixAsync("""
                                /// <summary>A host type.</summary>
                                public class C
                                {
                                    /// <summary>Accepts the struct.</summary>
                                    public static void Use({|E128217:Big value|}) { }
                                }
                                /// <summary>A large public struct.</summary>
                                public readonly struct Big
                                {
                                    internal readonly long A;
                                    internal readonly long B;
                                    internal readonly long C;
                                    internal readonly long D;

                                    internal Big(long value)
                                    {
                                        A = value;
                                        B = value;
                                        C = value;
                                        D = value;
                                    }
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

                                                                                                               public MutableBig(long value)
                                                                                                               {
                                                                                                                   A = value;
                                                                                                                   B = value;
                                                                                                                   C = value;
                                                                                                                   D = value;
                                                                                                               }
                                                                                                           }
                                                                                                           """, CodeFixTestRunner.StrictWarnings);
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

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_PassesALocalByIn()
    {
        return VerifyFixAsync(
            """
            class C
            {
                static void Use({|E128217:Big value|}) { }

                static void M()
                {
                    Big local = default;
                    Use(local);
                }
            }
            """ + Struct,
            """
            class C
            {
                static void Use(in Big value) { }

                static void M()
                {
                    Big local = default;
                    Use(in local);
                }
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_PassesAParameterByIn()
    {
        return VerifyFixAsync(
            """
            class C
            {
                static void Use({|E128217:Big value|}) { }

                static void M(in Big other) => Use(other);
            }
            """ + Struct,
            """
            class C
            {
                static void Use(in Big value) { }

                static void M(in Big other) => Use(in other);
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_PassesThisInAStructByIn()
    {
        return VerifyFixAsync(
            """
            class Host
            {
                internal static void Use({|E128217:Big value|}) { }
            }

            readonly struct Big
            {
                public readonly long A;
                public readonly long B;
                public readonly long C;
                public readonly long D;

                public Big(long value)
                {
                    A = value;
                    B = value;
                    C = value;
                    D = value;
                }

                public void Call() => Host.Use(this);
            }
            """,
            """
            class Host
            {
                internal static void Use(in Big value) { }
            }

            readonly struct Big
            {
                public readonly long A;
                public readonly long B;
                public readonly long C;
                public readonly long D;

                public Big(long value)
                {
                    A = value;
                    B = value;
                    C = value;
                    D = value;
                }

                public void Call() => Host.Use(in this);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_KeepsTheIndentationOfAWrappedArgument()
    {
        return VerifyFixAsync(
            """
            class C
            {
                private static Big _value = default;

                static void Use({|E128217:Big value|}) { }

                void M() => Use(
                    _value);
            }
            """ + Struct,
            """
            class C
            {
                private static Big _value = default;

                static void Use(in Big value) { }

                void M() => Use(
                    in _value);
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_KeepsTheNameOfANamedArgument()
    {
        return VerifyFixAsync(
            """
            class C
            {
                private static Big _value = default;

                static void Use({|E128217:Big value|}) { }

                void M() => Use(value: _value);
            }
            """ + Struct,
            """
            class C
            {
                private static Big _value = default;

                static void Use(in Big value) { }

                void M() => Use(value: in _value);
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_PassesNestedCallArgumentsByIn()
    {
        return VerifyFixAsync(
            """
            class C
            {
                private static Big _value = default;

                private static readonly Big[] _values = new Big[1];

                static int Use({|E128217:Big value|}) => 0;

                int M() => Use(_values[Use(_value)]);
            }
            """ + Struct,
            """
            class C
            {
                private static Big _value = default;

                private static readonly Big[] _values = new Big[1];

                static int Use(in Big value) => 0;

                int M() => Use(in _values[Use(in _value)]);
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_LeavesAConvertedArgumentAlone()
    {
        return VerifyFixAsync(
            """
            class C
            {
                static void Use({|E128217:Big value|}) { }

                static void M(Small small) => Use(small);
            }

            readonly struct Small
            {
                public readonly int A;

                public Small(int value) => A = value;

                public static implicit operator Big(Small value) => default;
            }
            """ + Struct,
            """
            class C
            {
                static void Use(in Big value) { }

                static void M(Small small) => Use(small);
            }

            readonly struct Small
            {
                public readonly int A;

                public Small(int value) => A = value;

                public static implicit operator Big(Small value) => default;
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_LeavesAQueryRangeVariableAlone()
    {
        return VerifyFixAsync(
            """
            using System.Linq;
            class C
            {
                static int Use({|E128217:Big value|}) => 0;

                static object M(Big[] items) => from item in items select Use(item);
            }
            """ + Struct,
            """
            using System.Linq;
            class C
            {
                static int Use(in Big value) => 0;

                static object M(Big[] items) => from item in items select Use(item);
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AppliesToAPrivateMethodWhenFriendAssembliesExist()
    {
        return VerifyFixAsync(
            FriendAssembly + """
                             class C
                             {
                                 private static void Use({|E128217:Big value|}) { }
                             }
                             """ + Struct,
            FriendAssembly + """
                             class C
                             {
                                 private static void Use(in Big value) { }
                             }
                             """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AppliesToAPublicMethodInAnInternalContainingType()
    {
        return VerifyFixAsync(
            """
            internal class Outer
            {
                public class Inner
                {
                    public static void Use({|E128217:Big value|}) { }
                }
            }
            """ + Struct,
            """
            internal class Outer
            {
                public class Inner
                {
                    public static void Use(in Big value) { }
                }
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAFriendAssemblySeesAnInternalMethod()
    {
        return VerifyNoFixAsync(
            FriendAssembly + """
                             class C
                             {
                                 internal static void Use({|E128217:Big value|}) { }
                             }
                             """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenASiblingOverloadHasTheFixedSignature()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                static void Use({|E128217:Big value|}) { }

                static void Use(in Big value) { }
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenASiblingOverloadDiffersOnlyByRef()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                static void Use({|E128217:Big value|}) { }

                static void Use(ref Big value) { }
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForAnAbstractMethod()
    {
        return VerifyNoFixAsync(
            """
            abstract class C
            {
                internal abstract void Use({|E128217:Big value|});
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForAnExternMethod()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                [System.Runtime.InteropServices.DllImport("native")]
                private static extern void Use({|E128217:Big value|});
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForAMethodThatHidesAnInheritedMember()
    {
        return VerifyNoFixAsync(
            """
            /// <summary>A base host.</summary>
            public class B
            {
                /// <summary>Accepts the struct.</summary>
                public void Use({|E128217:Big value|}) { }
            }

            class D : B
            {
                internal new void Use({|E128217:Big value|}) { }
            }
            """ + PublicStruct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForAProtectedMethod()
    {
        return VerifyNoFixAsync(
            """
            /// <summary>A host type.</summary>
            public class C
            {
                /// <summary>Accepts the struct.</summary>
                protected static void Use({|E128217:Big value|}) { }
            }
            """ + PublicStruct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForAPublicMethodInAPublicNestedType()
    {
        return VerifyNoFixAsync(
            """
            /// <summary>An outer host.</summary>
            public class Outer
            {
                /// <summary>An inner host.</summary>
                public class Inner
                {
                    /// <summary>Accepts the struct.</summary>
                    public static void Use({|E128217:Big value|}) { }
                }
            }
            """ + PublicStruct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheParameterIsPostIncremented()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                static void Use({|E128217:Big value|})
                {
                    value++;
                }
            }
            """ + IncrementableStruct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheParameterIsPreDecremented()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                static void Use({|E128217:Big value|})
                {
                    --value;
                }
            }
            """ + IncrementableStruct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheParameterIsPassedByRef()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                static void Use({|E128217:Big value|})
                {
                    Take(ref value);
                }

                static void Take(ref Big other) { }
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheParameterIsPassedByOut()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                static void Use({|E128217:Big value|})
                {
                    Fill(out value);
                }

                static void Fill(out Big other)
                {
                    other = default;
                }
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheParameterBecomesARefLocal()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                static long Use({|E128217:Big value|})
                {
                    ref Big alias = ref value;
                    return alias.A;
                }
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheParameterIsATupleDeconstructionTarget()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                static int Use({|E128217:Big value|})
                {
                    int count;
                    (value, count) = (default(Big), 1);
                    return count;
                }
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenALocalFunctionCapturesTheParameter()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                static long Use({|E128217:Big value|})
                {
                    long Read() => value.A;
                    return Read();
                }
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAQueryCapturesTheParameter()
    {
        return VerifyNoFixAsync(
            """
            using System.Linq;
            class C
            {
                static object Use({|E128217:Big value|})
                {
                    return from i in new[] { 1 } select value.A + i;
                }
            }
            """ + Struct);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForAnImplicitCollectionInitializerReference()
    {
        return VerifyNoFixAsync(
            """
            class Bag : System.Collections.IEnumerable
            {
                public void Add({|E128217:Big value|}) { }

                System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => throw null!;
            }

            class D
            {
                static Bag M() => new Bag { default(Big) };
            }
            """ + Struct);
    }
}
