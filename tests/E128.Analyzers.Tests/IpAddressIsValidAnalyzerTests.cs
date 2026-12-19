using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class IpAddressIsValidAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<IpAddressIsValidAnalyzer>(
            "using System.Net;\n\n" + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReportsDiscardedTryParseUsedAsABoolean()
    {
        return VerifyAsync("""
                           class C
                           {
                               bool M(string text)
                               {
                                   if ({|E128416:IPAddress.TryParse(text, out _)|})
                                   {
                                       return true;
                                   }

                                   return !{|E128416:IPAddress.TryParse(text, out _)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SkipsTryParseWhoseResultIsUsed()
    {
        return VerifyAsync("""
                           class C
                           {
                               IPAddress? M(string text)
                               {
                                   return IPAddress.TryParse(text, out var parsed) ? parsed : null;
                               }

                               bool Assigned(string text)
                               {
                                   bool ok = IPAddress.TryParse(text, out _);
                                   return ok;
                               }
                           }
                           """);
    }
}
