using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class IpAddressIsValidBranchCoverageTests
{
    private const string Preamble = "using System.Net;\n\n";

    private const string Utf8Stub =
        """
        namespace System.Net
        {
            internal sealed class IPAddress
            {
                public static bool IsValidUtf8(System.ReadOnlySpan<byte> input) => true;

                public static bool TryParseUtf8(System.ReadOnlySpan<byte> input, out IPAddress result)
                {
                    result = null;
                    return false;
                }
            }
        }
        """;

    private const string RefKindStub =
        """
        namespace System.Net
        {
            internal sealed class IPAddress
            {
                public static bool TryParse(ref string input, out IPAddress result)
                {
                    result = null;
                    return false;
                }

                public static bool TryParse(string input, ref IPAddress result)
                {
                    return false;
                }
            }
        }
        """;

    private const string PropertyOnlyStub =
        """
        namespace System.Net
        {
            internal sealed class IPAddress
            {
                public static bool IsValid => true;

                public static bool TryParse(string input, out IPAddress result)
                {
                    result = null;
                    return false;
                }
            }
        }
        """;

    private static readonly CodeFixTestOptions StubOptions =
        CodeFixTestRunner.StrictWarnings with { SuppressedDiagnosticIds = ["CS0436"] };

    private static Task VerifyAnalyzerAsync(string code, string stub = "")
    {
        return AnalyzerTestRunner.VerifyAsync<IpAddressIsValidAnalyzer>(
            Preamble + code + (stub.Length is 0 ? string.Empty : "\n\n" + stub),
            options: new AnalyzerTestOptions { SuppressedDiagnosticIds = ["CS0436"] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_DiscardedTryParse_WhenParenthesizedOrUsedAsLoopOrTernaryCondition()
    {
        return VerifyAnalyzerAsync("""
                                   class C
                                   {
                                       bool Parenthesized(string text)
                                       {
                                           return (({|E128416:IPAddress.TryParse(text, out _)|}));
                                       }

                                       int Loop(string text)
                                       {
                                           var count = 0;
                                           while ({|E128416:IPAddress.TryParse(text, out _)|})
                                           {
                                               count++;
                                               text = "x";
                                           }

                                           return count;
                                       }

                                       string Pick(string text) => {|E128416:IPAddress.TryParse(text, out _)|} ? "yes" : "no";
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReportsExplicitDiscards_ButNotAVariableNamedUnderscore()
    {
        return VerifyAnalyzerAsync("""
                                   class C
                                   {
                                       bool ImplicitType(string text) => {|E128416:IPAddress.TryParse(text, out var _)|};

                                       bool ExplicitType(string text) => {|E128416:IPAddress.TryParse(text, out IPAddress _)|};

                                       bool ReusedLocal(string text)
                                       {
                                           IPAddress _;
                                           return IPAddress.TryParse(text, out _);
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_UsesIsValidUtf8_WhenTryParseBindsToTheByteSpanOverload()
    {
        return CodeFixTestRunner.RunAsync<IpAddressIsValidAnalyzer, IpAddressIsValidCodeFixProvider>(
            Preamble + """
                       class C
                       {
                           bool M(System.ReadOnlySpan<byte> bytes) => {|E128416:IPAddress.TryParse(bytes, out _)|};
                       }
                       """,
            Preamble + """
                       class C
                       {
                           bool M(System.ReadOnlySpan<byte> bytes) => IPAddress.IsValidUtf8(bytes);
                       }
                       """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenOutArgumentIsAMemberAccess()
    {
        return VerifyAnalyzerAsync("""
                                   class C
                                   {
                                       sealed class Holder
                                       {
                                           public IPAddress Address = IPAddress.None;
                                       }

                                       bool M(string text, Holder holder)
                                       {
                                           return IPAddress.TryParse(text, out holder.Address);
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenInputOrOutArgumentUsesAnotherRefKind()
    {
        return VerifyAnalyzerAsync(
            """
            class C
            {
                bool RefInput(string text)
                {
                    return IPAddress.TryParse(ref text, out _);
                }

                bool RefResult(string text, IPAddress address)
                {
                    return IPAddress.TryParse(text, ref address);
                }
            }
            """,
            RefKindStub);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_DiscardedTryParse_WhenAnotherTypeDeclaresIsValidOnlyAsAProperty()
    {
        return VerifyAnalyzerAsync(
            """
            class C
            {
                bool M(string text)
                {
                    return {|E128416:IPAddress.TryParse(text, out _)|};
                }
            }
            """,
            PropertyOnlyStub);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_DiscardedTryParseUtf8_WhenTypeDeclaresIt()
    {
        return VerifyAnalyzerAsync(
            """
            class C
            {
                bool M(System.ReadOnlySpan<byte> bytes)
                {
                    return {|E128416:IPAddress.TryParseUtf8(bytes, out _)|};
                }
            }
            """,
            Utf8Stub);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_RewritesTryParseUtf8ToIsValidUtf8()
    {
        return CodeFixTestRunner.RunAsync<IpAddressIsValidAnalyzer, IpAddressIsValidCodeFixProvider>(
            Preamble
            + """
              class C
              {
                  bool M(System.ReadOnlySpan<byte> bytes) => {|E128416:IPAddress.TryParseUtf8(bytes, out _)|};
              }
              """
            + "\n\n"
            + Utf8Stub,
            Preamble
            + """
              class C
              {
                  bool M(System.ReadOnlySpan<byte> bytes) => IPAddress.IsValidUtf8(bytes);
              }
              """
            + "\n\n"
            + Utf8Stub,
            options: StubOptions);
    }
}
