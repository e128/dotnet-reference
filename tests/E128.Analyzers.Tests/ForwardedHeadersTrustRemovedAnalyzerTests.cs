using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ForwardedHeadersTrustRemovedAnalyzerTests
{
    private const string Stubs = """
        using System.Collections.Generic;

        namespace Microsoft.AspNetCore.HttpOverrides
        {
            public class ForwardedHeadersOptions
            {
                public IList<string> KnownProxies { get; } = new List<string>();
                public IList<string> KnownNetworks { get; } = new List<string>();
                public IList<string> KnownIPNetworks { get; } = new List<string>();
                public int? ForwardLimit { get; set; }
            }
        }
        """;

    private static Task VerifyAsync(string body)
    {
        return AnalyzerTestRunner.VerifyAsync<ForwardedHeadersTrustRemovedAnalyzer>(
            Stubs + "\nclass C\n{\n    void M(Microsoft.AspNetCore.HttpOverrides.ForwardedHeadersOptions options)\n    {\n"
            + body
            + "\n    }\n}");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ClearKnownProxies_Fires()
    {
        return VerifyAsync("        {|E128346:options.KnownProxies.Clear()|};");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ClearThenAdd_Silent()
    {
        return VerifyAsync("""
                    options.KnownNetworks.Clear();
                    options.KnownNetworks.Add("10.0.0.0/8");
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NullForwardLimit_Fires()
    {
        return VerifyAsync("        {|E128346:options.ForwardLimit = null|};");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ClearOnAnotherType_Silent()
    {
        return VerifyAsync("""
                    var list = new System.Collections.Generic.List<string>();
                    list.Clear();
            """);
    }
}
