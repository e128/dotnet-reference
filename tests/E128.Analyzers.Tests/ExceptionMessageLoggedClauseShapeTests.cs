using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ExceptionMessageLoggedClauseShapeTests
{
    private const string Prelude = """
        using System;
        using Microsoft.Extensions.Logging;

        class C
        {
            private readonly ILogger logger;
            C(ILogger logger) => this.logger = logger;
            void Work() { }

        """;

    private static readonly ReferenceAssemblies Net100WithLogging = ReferenceAssemblies.Net.Net100
        .AddPackages([new PackageIdentity("Microsoft.Extensions.Logging.Abstractions", "10.0.13")]);

    private static Task VerifyAsync(string members)
    {
        return AnalyzerTestRunner.VerifyAsync<ExceptionMessageLoggedWithoutExceptionAnalyzer>(
            Prelude + members + "\n}\n",
            options: new AnalyzerTestOptions { References = Net100WithLogging });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheEnclosingClauseThrowsWithoutTheCaughtException()
    {
        return VerifyAsync("""
                void Anonymous()
                {
                    try { Work(); }
                    catch (Exception ex)
                    {
                        try { Work(); }
                        catch
                        {
                            logger.LogWarning("Failed: {Reason}", {|E128396:ex.Message|});
                            throw new InvalidOperationException("inner");
                        }
                    }
                }

                void Unnamed()
                {
                    try { Work(); }
                    catch (Exception ex)
                    {
                        try { Work(); }
                        catch (InvalidOperationException)
                        {
                            logger.LogWarning("Failed: {Reason}", {|E128396:ex.Message|});
                            throw new InvalidOperationException("inner");
                        }
                    }
                }

                void Unrelated()
                {
                    try { Work(); }
                    catch (Exception ex)
                    {
                        logger.LogWarning("Failed: {Reason}", {|E128396:ex.Message|});
                        throw new InvalidOperationException("other");
                    }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnAssignmentPrecedesTheMessageLocal()
    {
        return VerifyAsync("""
                void M()
                {
                    try { Work(); }
                    catch (Exception ex)
                    {
                        ex.Data["seen"] = true;
                        var reason = ex.Message;
                        logger.LogWarning("Failed: {Reason}", {|E128396:reason|});
                    }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheExceptionRidesInTheArgumentsOrTheCallIsNotALog()
    {
        return VerifyAsync("""
                void M()
                {
                    try { Work(); }
                    catch (Exception ex)
                    {
                        logger.LogWarning("Failed: {Reason} {Error}", new object[] { ex.Message, ex });
                        logger.LogWarning("Failed: {Reason} {Error}", ex.Message, ex);
                        using var scope = logger.BeginScope(ex.Message);
                        using var formatted = logger.BeginScope("Scope {Reason}", ex.Message);
                    }
                }
            """);
    }
}
