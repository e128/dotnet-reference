using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class IpAddressIsValidCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<IpAddressIsValidAnalyzer, IpAddressIsValidCodeFixProvider>(
            "using System.Net;\n\n" + source,
            "using System.Net;\n\n" + fixedCode,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_RewritesDiscardedTryParseToIsValid()
    {
        return VerifyFixAsync(
            """
            class C
            {
                bool M(string text) => {|E128416:IPAddress.TryParse(text, out _)|};
            }
            """,
            """
            class C
            {
                bool M(string text) => IPAddress.IsValid(text);
            }
            """);
    }
}
