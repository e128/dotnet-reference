using System;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraCorsWildcardTests
{
    private const string OpenBuilder =
        """
        namespace Microsoft.AspNetCore.Cors.Infrastructure
        {
            public class CorsPolicyBuilder
            {
                public CorsPolicyBuilder AllowAnyOrigin() => this;

                public CorsPolicyBuilder AllowCredentials() => this;

                public CorsPolicyBuilder SetIsOriginAllowed(System.Func<string, bool> isOriginAllowed) => this;
            }
        }
        """;

    private static readonly AnalyzerTestOptions CorsOptions = new() { Sources = [TestStubs.AspNetCoreCors] };

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new CorsWildcardWithCredentialsAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnInvocationHasNoMethodSymbol()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            class C
            {
                void M()
                {
                    Missing();
                }
            }
            """,
            options: new AnalyzerTestOptions
            {
                Sources = [TestStubs.AspNetCoreCors],
                CompilerDiagnostics = CompilerDiagnostics.None,
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCallsAreUnqualifiedInADerivedBuilder()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            using Microsoft.AspNetCore.Cors.Infrastructure;

            class Derived : CorsPolicyBuilder
            {
                void M(CorsPolicyBuilder other)
                {
                    other.AllowAnyOrigin();
                    AllowCredentials();
                    SetIsOriginAllowed(_ => true);
                }
            }
            """,
            options: new AnalyzerTestOptions { Sources = [OpenBuilder] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheScopeFallsBackToTheCompilationRoot()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            using Microsoft.AspNetCore.Cors.Infrastructure;

            var builder = new CorsPolicyBuilder();
            builder.AllowCredentials();
            {|E128241:builder.SetIsOriginAllowed(_ => true)|};
            """,
            options: new AnalyzerTestOptions
            {
                Sources = [TestStubs.AspNetCoreCors],
                OutputKind = OutputKind.ConsoleApplication,
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnotherInvocationInScopeHasNoMethodSymbol()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            using Microsoft.AspNetCore.Cors.Infrastructure;

            class C
            {
                void M(CorsPolicyBuilder builder)
                {
                    builder.AllowCredentials();
                    Missing();
                    {|E128241:builder.SetIsOriginAllowed(_ => true)|};
                }
            }
            """,
            options: new AnalyzerTestOptions
            {
                Sources = [TestStubs.AspNetCoreCors],
                CompilerDiagnostics = CompilerDiagnostics.None,
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnotherMethodInScopeIsUnrelated()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            using System;
            using Microsoft.AspNetCore.Cors.Infrastructure;

            class C
            {
                void M(CorsPolicyBuilder builder)
                {
                    builder.AllowCredentials();
                    Console.WriteLine();
                    {|E128241:builder.SetIsOriginAllowed(_ => true)|};
                }
            }
            """,
            options: CorsOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheOriginCheckIsADelegateVariable()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            using System;
            using Microsoft.AspNetCore.Cors.Infrastructure;

            class C
            {
                void M()
                {
                    Func<string, bool> allow = _ => true;
                    var builder = new CorsPolicyBuilder();
                    builder.SetIsOriginAllowed(allow).AllowCredentials();
                }
            }
            """,
            options: CorsOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLambdaBlockHasNoReturn()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            using Microsoft.AspNetCore.Cors.Infrastructure;

            class C
            {
                void M()
                {
                    var builder = new CorsPolicyBuilder();
                    builder.SetIsOriginAllowed(origin => { }).AllowCredentials();
                }
            }
            """,
            options: new AnalyzerTestOptions
            {
                Sources = [TestStubs.AspNetCoreCors],
                CompilerDiagnostics = CompilerDiagnostics.None,
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLambdaBlockEndsWithANonReturnStatement()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            using System;
            using Microsoft.AspNetCore.Cors.Infrastructure;

            class C
            {
                void M()
                {
                    var builder = new CorsPolicyBuilder();
                    builder.SetIsOriginAllowed(origin =>
                    {
                        return true;
                        Console.WriteLine(origin);
                    }).AllowCredentials();
                }
            }
            """,
            options: new AnalyzerTestOptions
            {
                Sources = [TestStubs.AspNetCoreCors],
                CompilerDiagnostics = CompilerDiagnostics.None,
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenABlockReturnHasNoExpression()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            using Microsoft.AspNetCore.Cors.Infrastructure;

            class C
            {
                void M()
                {
                    var builder = new CorsPolicyBuilder();
                    builder.SetIsOriginAllowed(origin =>
                    {
                        return;
                    }).AllowCredentials();
                }
            }
            """,
            options: new AnalyzerTestOptions
            {
                Sources = [TestStubs.AspNetCoreCors],
                CompilerDiagnostics = CompilerDiagnostics.None,
            });
    }
}
