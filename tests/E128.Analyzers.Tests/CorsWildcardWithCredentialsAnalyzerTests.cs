using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CorsWildcardWithCredentialsAnalyzerTests
{
    private static readonly AnalyzerTestOptions Options = new() { Sources = [TestStubs.AspNetCoreCors] };

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnyOriginPrecedesCredentials()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            using Microsoft.AspNetCore.Cors.Infrastructure;

            class C
            {
                void M()
                {
                    var builder = new CorsPolicyBuilder();
                    {|E128241:builder.AllowAnyOrigin()|}.AllowCredentials();
                }
            }
            """,
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenCredentialsPrecedeAnyOrigin()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            using Microsoft.AspNetCore.Cors.Infrastructure;

            class C
            {
                void M()
                {
                    var builder = new CorsPolicyBuilder();
                    {|E128241:builder.AllowCredentials().AllowAnyOrigin()|};
                }
            }
            """,
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenOnlyAnyOriginIsSet()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            using Microsoft.AspNetCore.Cors.Infrastructure;

            class C
            {
                void M()
                {
                    var builder = new CorsPolicyBuilder();
                    builder.AllowAnyOrigin();
                }
            }
            """,
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenOnlyCredentialsAreSet()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            using Microsoft.AspNetCore.Cors.Infrastructure;

            class C
            {
                void M()
                {
                    var builder = new CorsPolicyBuilder();
                    builder.AllowCredentials();
                }
            }
            """,
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNamedOriginsAreSetWithCredentials()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            using Microsoft.AspNetCore.Cors.Infrastructure;

            class C
            {
                void M()
                {
                    var builder = new CorsPolicyBuilder();
                    builder.WithOrigins("https://example.test").AllowCredentials();
                }
            }
            """,
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForAUserTypeWithTheSameMethodNames()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            class PolicyBuilder
            {
                public PolicyBuilder AllowAnyOrigin() => this;
                public PolicyBuilder AllowCredentials() => this;
            }

            class C
            {
                void M()
                {
                    var builder = new PolicyBuilder();
                    builder.AllowAnyOrigin().AllowCredentials();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheAssemblyHasNoCorsBuilder()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>("""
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
    public Task Reports_WhenTheOriginCheckAlwaysReturnsTrueWithCredentials()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            using Microsoft.AspNetCore.Cors.Infrastructure;

            class C
            {
                void M()
                {
                    var builder = new CorsPolicyBuilder();
                    {|E128241:builder.SetIsOriginAllowed(_ => true)|}.AllowCredentials();
                }
            }
            """,
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenABlockLambdaSeparatesTheCalls()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            using Microsoft.AspNetCore.Cors.Infrastructure;

            class C
            {
                void M(CorsPolicyBuilder builder)
                {
                    builder.AllowCredentials();
                    {|E128241:builder.SetIsOriginAllowed(origin => { return true; })|};
                }
            }
            """,
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnyOriginHasNoCredentials()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            using Microsoft.AspNetCore.Cors.Infrastructure;

            class C
            {
                void M()
                {
                    var builder = new CorsPolicyBuilder();
                    builder.SetIsOriginAllowed(_ => true).AllowAnyHeader();
                }
            }
            """,
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheOriginCheckIsReal()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            using Microsoft.AspNetCore.Cors.Infrastructure;

            class C
            {
                void M()
                {
                    var builder = new CorsPolicyBuilder();
                    builder.SetIsOriginAllowed(origin => origin == "https://app.example.com").AllowCredentials();
                }
            }
            """,
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenABlockLambdaReturnsFalseForABlockedOrigin()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            using Microsoft.AspNetCore.Cors.Infrastructure;

            class C
            {
                static bool IsBlocked(string origin) => origin.EndsWith(".evil.example");

                void M()
                {
                    var builder = new CorsPolicyBuilder();
                    builder.SetIsOriginAllowed(origin =>
                    {
                        if (IsBlocked(origin))
                        {
                            return false;
                        }

                        return true;
                    }).AllowCredentials();
                }
            }
            """,
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenABlockLambdaReturnsTrueOnEveryBranch()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            using Microsoft.AspNetCore.Cors.Infrastructure;

            class C
            {
                void M(CorsPolicyBuilder builder, bool flag)
                {
                    {|E128241:builder.SetIsOriginAllowed(origin =>
                    {
                        if (flag)
                        {
                            return true;
                        }

                        return true;
                    })|}.AllowCredentials();
                }
            }
            """,
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOnlyANestedLocalFunctionReturnsFalse()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            using Microsoft.AspNetCore.Cors.Infrastructure;

            class C
            {
                void M(CorsPolicyBuilder builder)
                {
                    {|E128241:builder.SetIsOriginAllowed(origin =>
                    {
                        bool Never() { return false; }

                        return true;
                    })|}.AllowCredentials();
                }
            }
            """,
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCredentialsBelongToADifferentPolicy()
    {
        return AnalyzerTestRunner.VerifyAsync<CorsWildcardWithCredentialsAnalyzer>(
            """
            using Microsoft.AspNetCore.Cors.Infrastructure;

            class C
            {
                void M()
                {
                    var publicPolicy = new CorsPolicyBuilder();
                    publicPolicy.SetIsOriginAllowed(_ => true);

                    var spaPolicy = new CorsPolicyBuilder();
                    spaPolicy.WithOrigins("https://app.example.com").AllowCredentials();
                }
            }
            """,
            options: Options);
    }
}
