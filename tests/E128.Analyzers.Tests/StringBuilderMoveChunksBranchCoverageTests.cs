using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class StringBuilderMoveChunksBranchCoverageTests
{
    private const string Preamble = "using System.Text;\n\n";

    private const string MoveChunksStub =
        """
        namespace System.Text
        {
            internal sealed class StringBuilder
            {
                public StringBuilder(string value)
                {
                }

                public override string ToString() => string.Empty;

                public StringBuilder Clear() => this;

                public static StringBuilder MoveChunks(StringBuilder source) => source;
            }
        }
        """;

    private const string PropertyOnlyStub =
        """
        namespace System.Text
        {
            internal sealed class StringBuilder
            {
                public StringBuilder(string value)
                {
                }

                public override string ToString() => string.Empty;

                public StringBuilder Clear() => this;

                public static int MoveChunks => 0;
            }
        }
        """;

    private static readonly CodeFixTestOptions StubOptions =
        CodeFixTestRunner.StrictWarnings with { SuppressedDiagnosticIds = ["CS0436"] };

    private static Task VerifyAnalyzerAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<StringBuilderMoveChunksAnalyzer>(Preamble + code);
    }

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<StringBuilderMoveChunksAnalyzer, StringBuilderMoveChunksCodeFixProvider>(
            Preamble + source + "\n\n" + MoveChunksStub,
            Preamble + fixedCode + "\n\n" + MoveChunksStub,
            options: StubOptions);
    }

    private static Task VerifyFixWithoutUsingAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<StringBuilderMoveChunksAnalyzer, StringBuilderMoveChunksCodeFixProvider>(
            source + "\n\n" + MoveChunksStub,
            fixedCode + "\n\n" + MoveChunksStub,
            options: StubOptions);
    }

    private static Task VerifyNullableFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<StringBuilderMoveChunksAnalyzer, StringBuilderMoveChunksCodeFixProvider>(
            "#nullable enable\n" + Preamble + source + "\n\n" + MoveChunksStub,
            "#nullable enable\n" + Preamble + fixedCode + "\n\n" + MoveChunksStub,
            options: StubOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_Snapshot_WhenTargetTypedNewAndUnrelatedStatementsPrecedeClear()
    {
        return VerifyAnalyzerAsync("""
                                   class C
                                   {
                                       StringBuilder M(StringBuilder source, int other)
                                       {
                                           {|E128415:StringBuilder snapshot = new(source.ToString());|}
                                           other++;
                                           { }
                                           source.Clear();
                                           return snapshot;
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNoClearOfTheSourceFollowsTheSnapshot()
    {
        return VerifyAnalyzerAsync("""
                                   class C
                                   {
                                       void DeclarationIsLast(StringBuilder source)
                                       {
                                           var snapshot = new StringBuilder(source.ToString());
                                       }

                                       void NoClearFollows(StringBuilder source, int other)
                                       {
                                           var snapshot = new StringBuilder(source.ToString());
                                           other++;
                                       }

                                       void ClearsAnotherBuilder(StringBuilder source, StringBuilder other)
                                       {
                                           var snapshot = new StringBuilder(source.ToString());
                                           other.Clear();
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenInitializerIsNotASingleToStringSnapshot()
    {
        return VerifyAnalyzerAsync("""
                                   class C
                                   {
                                       StringBuilder Make() => new StringBuilder();

                                       void NoInitializer(StringBuilder source)
                                       {
                                           StringBuilder snapshot;
                                           snapshot = source;
                                           source.Clear();
                                       }

                                       void FromCall(StringBuilder source)
                                       {
                                           var snapshot = Make();
                                           source.Clear();
                                       }

                                       void ObjectInitializerWithoutArguments(StringBuilder source)
                                       {
                                           var snapshot = new StringBuilder { Capacity = 4 };
                                           source.Clear();
                                       }

                                       void EmptyArguments(StringBuilder source)
                                       {
                                           var snapshot = new StringBuilder();
                                           source.Clear();
                                       }

                                       void TwoArguments(StringBuilder source)
                                       {
                                           var snapshot = new StringBuilder(source.ToString(), 16);
                                           source.Clear();
                                       }

                                       void ArgumentIsNotAnInvocation(StringBuilder source)
                                       {
                                           var snapshot = new StringBuilder("seed");
                                           source.Clear();
                                       }

                                       void TwoDeclarators(StringBuilder source)
                                       {
                                           StringBuilder first = new StringBuilder(source.ToString()), second = new StringBuilder();
                                           source.Clear();
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenArgumentIsNotAParameterlessToStringOfAStringBuilder()
    {
        return VerifyAnalyzerAsync("""
                                   class C
                                   {
                                       void ToStringWithArguments(StringBuilder source)
                                       {
                                           var snapshot = new StringBuilder(source.ToString(0, 1));
                                           source.Clear();
                                       }

                                       void ToStringWithoutReceiver(StringBuilder source)
                                       {
                                           var snapshot = new StringBuilder(ToString());
                                           source.Clear();
                                       }

                                       void OtherMethodName(StringBuilder source)
                                       {
                                           var snapshot = new StringBuilder(source.GetHashCode());
                                           source.Clear();
                                       }

                                       void ToStringOnString(string text, StringBuilder source)
                                       {
                                           var snapshot = new StringBuilder(text.ToString());
                                           source.Clear();
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UsesMoveChunks_WhenDeclarationUsesVar()
    {
        return VerifyFixAsync(
            """
            class C
            {
                StringBuilder M(StringBuilder source)
                {
                    {|E128415:var snapshot = new StringBuilder(source.ToString());|}
                    source.Clear();
                    return snapshot;
                }
            }
            """,
            """
            class C
            {
                StringBuilder M(StringBuilder source)
                {
                    var snapshot = StringBuilder.MoveChunks(source);
                    return snapshot;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UsesMoveChunks_WhenDeclarationUsesExplicitTypeAndTargetTypedNew()
    {
        return VerifyFixAsync(
            """
            class C
            {
                StringBuilder M(StringBuilder source)
                {
                    {|E128415:StringBuilder snapshot = new(source.ToString());|}
                    source.Clear();
                    return snapshot;
                }
            }
            """,
            """
            class C
            {
                StringBuilder M(StringBuilder source)
                {
                    StringBuilder snapshot = StringBuilder.MoveChunks(source);
                    return snapshot;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UsesMoveChunks_WhenDeclarationUsesQualifiedType()
    {
        return VerifyFixAsync(
            """
            class C
            {
                System.Text.StringBuilder M(System.Text.StringBuilder source)
                {
                    {|E128415:System.Text.StringBuilder snapshot = new System.Text.StringBuilder(source.ToString());|}
                    source.Clear();
                    return snapshot;
                }
            }
            """,
            """
            class C
            {
                System.Text.StringBuilder M(System.Text.StringBuilder source)
                {
                    System.Text.StringBuilder snapshot = StringBuilder.MoveChunks(source);
                    return snapshot;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_QualifiesMoveChunks_WhenVarHasNoSystemTextUsing()
    {
        return VerifyFixWithoutUsingAsync(
            """
            class C
            {
                System.Text.StringBuilder M(System.Text.StringBuilder source)
                {
                    {|E128415:var snapshot = new System.Text.StringBuilder(source.ToString());|}
                    source.Clear();
                    return snapshot;
                }
            }
            """,
            """
            class C
            {
                System.Text.StringBuilder M(System.Text.StringBuilder source)
                {
                    var snapshot = System.Text.StringBuilder.MoveChunks(source);
                    return snapshot;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UsesUnannotatedReceiver_WhenDeclarationIsNullable()
    {
        return VerifyNullableFixAsync(
            """
            class C
            {
                StringBuilder? M(StringBuilder source)
                {
                    {|E128415:StringBuilder? snapshot = new StringBuilder(source.ToString());|}
                    source.Clear();
                    return snapshot;
                }
            }
            """,
            """
            class C
            {
                StringBuilder? M(StringBuilder source)
                {
                    StringBuilder? snapshot = StringBuilder.MoveChunks(source);
                    return snapshot;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenMoveChunksIsNotAMethod()
    {
        return CodeFixTestRunner.NoFixAsync<StringBuilderMoveChunksAnalyzer, StringBuilderMoveChunksCodeFixProvider>(
            Preamble
            + """
              class C
              {
                  StringBuilder M(StringBuilder source)
                  {
                      {|E128415:var snapshot = new StringBuilder(source.ToString());|}
                      source.Clear();
                      return snapshot;
                  }
              }
              """
            + "\n\n"
            + PropertyOnlyStub,
            StubOptions);
    }
}
