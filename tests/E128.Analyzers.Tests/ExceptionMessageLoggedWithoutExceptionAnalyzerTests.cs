using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ExceptionMessageLoggedWithoutExceptionAnalyzerTests
{
    private const string Prelude = """
        using System;
        using Microsoft.Extensions.Logging;

        static partial class LogMessages
        {
            [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "Failed for {Tenant}: {Reason}")]
            public static partial void LogFailed(ILogger logger, Guid tenant, string reason);

            [LoggerMessage(EventId = 2, Level = LogLevel.Warning, Message = "Failed for {Tenant}")]
            public static partial void LogFailedWithException(ILogger logger, Exception exception, Guid tenant);

            public static partial void LogFailed(ILogger logger, Guid tenant, string reason) { }

            public static partial void LogFailedWithException(ILogger logger, Exception exception, Guid tenant) { }
        }

        class C
        {
            private readonly ILogger logger;
            C(ILogger logger) => this.logger = logger;
            void Work() { }

        """;

    private static AnalyzerTestOptions Options => new() { References = Net100WithLogging };

    private static readonly ReferenceAssemblies Net100WithLogging = ReferenceAssemblies.Net.Net100
        .AddPackages([new PackageIdentity("Microsoft.Extensions.Logging.Abstractions", "10.0.13")]);

    private static Task VerifyAsync(string members)
    {
        return AnalyzerTestRunner.VerifyAsync<ExceptionMessageLoggedWithoutExceptionAnalyzer>(
            Prelude + members + "\n}\n",
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_LoggerMessageMethodThatTakesOnlyMessage()
    {
        return VerifyAsync("""
                void M(Guid tenant)
                {
                    try { Work(); }
                    catch (Exception ex) { LogMessages.LogFailed(logger, tenant, {|E128396:ex.Message|}); }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_LevelExtensionCall()
    {
        return VerifyAsync("""
                void M()
                {
                    try { Work(); }
                    catch (Exception ex)
                    {
                        logger.LogWarning("Failed: {Reason}", {|E128396:ex.Message|});
                        logger.LogError("Failed: {Reason}", {|E128396:ex.Message|});
                        logger.Log(LogLevel.Information, "Failed: {Reason}", {|E128396:ex.Message|});
                    }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_MessageInsideInterpolatedStringOrConcatenation()
    {
        return VerifyAsync("""
                void M()
                {
                    try { Work(); }
                    catch (InvalidOperationException error)
                    {
                        logger.LogError($"Failed: {{|E128396:error.Message|}}");
                        logger.LogError("Failed: " + {|E128396:error.Message|});
                    }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_MessageHeldInLocalOfSameClause()
    {
        return VerifyAsync("""
                void M()
                {
                    try { Work(); }
                    catch (Exception ex)
                    {
                        var reason = ex.Message;
                        logger.LogWarning("Failed: {Reason}", {|E128396:reason|});
                    }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMessageLocalIsReassigned()
    {
        return VerifyAsync("""
                void M()
                {
                    try { Work(); }
                    catch (Exception ex)
                    {
                        var reason = ex.Message;
                        reason = "retry";
                        logger.LogWarning("Failed: {Reason}", reason);
                    }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_FullyQualifiedStaticExtensionCall()
    {
        return VerifyAsync("""
                void M()
                {
                    try { Work(); }
                    catch (Exception ex)
                    {
                        Microsoft.Extensions.Logging.LoggerExtensions.LogWarning(logger, "Failed: {Reason}", {|E128396:ex.Message|});
                    }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_InsideLambdaInCatchClause()
    {
        return VerifyAsync("""
                void M(Action<string> sink)
                {
                    try { Work(); }
                    catch (Exception ex)
                    {
                        sink = _ => logger.LogWarning("Failed: {Reason}", {|E128396:ex.Message|});
                    }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCatchClauseRethrowsException()
    {
        return VerifyAsync("""
                void M()
                {
                    try { Work(); }
                    catch (Exception ex)
                    {
                        logger.LogWarning("Failed: {Reason}", ex.Message);
                        throw;
                    }
                }

                void N()
                {
                    try { Work(); }
                    catch (Exception ex)
                    {
                        logger.LogWarning("Failed: {Reason}", ex.Message);
                        throw new InvalidOperationException("wrapped", ex);
                    }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenExceptionIsPassed()
    {
        return VerifyAsync("""
                void M(Guid tenant)
                {
                    try { Work(); }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "Failed: {Reason}", ex.Message);
                        LogMessages.LogFailedWithException(logger, ex, tenant);
                        logger.LogWarning("Failed: {Error}", ex);
                        logger.LogWarning("Failed: {Reason} {Error}", ex.Message, ex);
                        logger.LogWarning(ex.InnerException, "Failed: {Reason}", ex.Message);
                    }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMethodHasExceptionParameter()
    {
        return VerifyAsync("""
                void M()
                {
                    try { Work(); }
                    catch (Exception ex)
                    {
                        logger.LogWarning((Exception)null, "Failed: {Reason}", ex.Message);
                    }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForMessageOutsideCatchClause()
    {
        return VerifyAsync("""
                void M(Exception stored)
                {
                    logger.LogWarning("Failed: {Reason}", stored.Message);
                }

                void N(Exception stored)
                {
                    try { Work(); }
                    catch (Exception ex) { }
                    logger.LogWarning("Failed: {Reason}", stored.Message);
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForMessageOfAnotherException()
    {
        return VerifyAsync("""
                void M(Exception other)
                {
                    try { Work(); }
                    catch (Exception ex)
                    {
                        logger.LogWarning("Failed: {Reason}", other.Message);
                        logger.LogWarning("Failed: {Reason}", ex.InnerException.Message);
                    }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMessageIsNotLogged()
    {
        return VerifyAsync("""
                void M(Action<string> report)
                {
                    try { Work(); }
                    catch (Exception ex)
                    {
                        report(ex.Message);
                        logger.LogWarning("Failed");
                        Console.WriteLine(ex.Message);
                    }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForProjectLoggerWrapperWithoutAttribute()
    {
        return VerifyAsync("""
                static void LogLine(ILogger logger, string line) { }

                void M()
                {
                    try { Work(); }
                    catch (Exception ex) { LogLine(logger, ex.Message); }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForLoggerTypeDeclaredByApplication()
    {
        return AnalyzerTestRunner.VerifyAsync<ExceptionMessageLoggedWithoutExceptionAnalyzer>("""
            using System;

            namespace Microsoft.Extensions.Logging
            {
                public interface ILogger { }

                public static class LoggerExtensions
                {
                    public static void LogWarning(this ILogger logger, string message, params object[] args) { }
                }
            }

            class C
            {
                void M(Microsoft.Extensions.Logging.ILogger logger)
                {
                    try { }
                    catch (Exception ex) { Microsoft.Extensions.Logging.LoggerExtensions.LogWarning(logger, "Failed: {Reason}", ex.Message); }
                }
            }
            """, options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLocalInitializerDoesNotHoldTheCaughtMessage()
    {
        return VerifyAsync("""
                void M()
                {
                    try { Work(); }
                    catch (Exception ex)
                    {
                        var reason = "retry";
                        logger.LogWarning("Failed: {Reason}", reason);
                    }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLocalIsReassignedAfterTheLogCall()
    {
        return VerifyAsync("""
                void M()
                {
                    try { Work(); }
                    catch (Exception ex)
                    {
                        var reason = ex.Message;
                        logger.LogWarning("Failed: {Reason}", {|E128396:reason|});
                        reason = "retry";
                    }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnotherAssignmentSitsBetweenLocalAndLogCall()
    {
        return VerifyAsync("""
                void M()
                {
                    try { Work(); }
                    catch (Exception ex)
                    {
                        var reason = ex.Message;
                        ex.Data["seen"] = true;
                        logger.LogWarning("Failed: {Reason}", {|E128396:reason|});
                    }
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForLocalExceptionMessageDeclaredOutsideCatch()
    {
        return VerifyAsync("""
                void M()
                {
                    var stored = new Exception("failed");
                    try { Work(); }
                    catch (Exception ex) { _ = ex; }
                    logger.LogWarning("Failed: {Reason}", stored.Message);
                }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCodeIsGenerated()
    {
        return AnalyzerTestRunner.VerifyAsync<ExceptionMessageLoggedWithoutExceptionAnalyzer>("""
            // <auto-generated/>
            using System;
            using Microsoft.Extensions.Logging;

            class C
            {
                void M(ILogger logger)
                {
                    try { }
                    catch (Exception ex) { logger.LogWarning("Failed: {Reason}", ex.Message); }
                }
            }
            """, options: Options);
    }
}
