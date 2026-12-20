using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DisplayStringIdentityAnalyzerCalleeTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCalleeThatReceivesTheStringDoesNotResolve()
    {
        return AnalyzerTestRunner.VerifyAsync<DisplayStringIdentityAnalyzer>(
            """
            using Microsoft.CodeAnalysis;

            class C
            {
                static void M(ITypeSymbol type)
                {
                    Missing(type.ToDisplayString());
                }
            }
            """,
            options: new AnalyzerTestOptions
            {
                AdditionalReferences = RoslynApiReferences.All,
                CompilerDiagnostics = CompilerDiagnostics.None
            });
    }
}
