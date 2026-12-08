using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class WeakTlsSwitchCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<FipsTlsVersionAnalyzer, WeakTlsSwitchCodeFixProvider>(source, fixedCode);
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<FipsTlsVersionAnalyzer, WeakTlsSwitchCodeFixProvider>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RemovesTheStrongCryptoSwitchStatement()
    {
        return VerifyFixAsync(
            """
            using System;
            class C
            {
                void M()
                {
                    {|E128146:AppContext.SetSwitch("Switch.System.Net.DontEnableSchUseStrongCrypto", true)|};
                }
            }
            """,
            """
            using System;
            class C
            {
                void M()
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RemovesTheSystemDefaultSwitchStatement()
    {
        return VerifyFixAsync(
            """
            using System;
            class C
            {
                void M()
                {
                    {|E128146:AppContext.SetSwitch("Switch.System.Net.DontEnableSystemDefaultTlsVersions", true)|};
                }
            }
            """,
            """
            using System;
            class C
            {
                void M()
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheSwitchIsTheWholeBracelessIfBody()
    {
        return VerifyNoFixAsync("""
                                using System;
                                class C
                                {
                                    void M(bool enable)
                                    {
                                        if (enable)
                                            {|E128146:AppContext.SetSwitch("Switch.System.Net.DontEnableSchUseStrongCrypto", true)|};
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForTheProtocolLiteralShape()
    {
        return VerifyNoFixAsync("""
                                using System.Security.Authentication;
                                class C
                                {
                                    void M()
                                    {
                                        var p = {|E128146:SslProtocols.Tls|};
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForTheWeakBitCastShape()
    {
        return VerifyNoFixAsync("""
                                using System.Security.Authentication;
                                class C
                                {
                                    void M()
                                    {
                                        var p = {|E128146:(SslProtocols)192|};
                                    }
                                }
                                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheSwitchSitsInsideAConditionalDirective()
    {
        return VerifyNoFixAsync("""
                                using System;
                                class C
                                {
                                    void M()
                                    {
                                #if true
                                        {|E128146:AppContext.SetSwitch("Switch.System.Net.DontEnableSchUseStrongCrypto", true)|};
                                #endif
                                    }
                                }
                                """);
    }
}
