using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class LoggingProviderAfterMinimumLevelAnalyzerTests
{
    private const string LoggingStubs =
        """
        namespace Microsoft.Extensions.Logging
        {
            public enum LogLevel
            {
                Trace,
                Debug,
                Information,
                Warning,
                Error,
                Critical,
                None,
            }

            public interface ILoggingBuilder
            {
            }

            public static class LoggingBuilderExtensions
            {
                public static ILoggingBuilder SetMinimumLevel(this ILoggingBuilder builder, LogLevel level) => builder;

                public static ILoggingBuilder ClearProviders(this ILoggingBuilder builder) => builder;
            }
        }
        """;

    private static string Source(string body)
    {
        return "using Microsoft.Extensions.Logging;\n"
               + LoggingStubs
               + """

                 class Builder : Microsoft.Extensions.Logging.ILoggingBuilder
                 {
                 }

                 class C
                 {
                     public Microsoft.Extensions.Logging.ILoggingBuilder Logging { get; } = new Builder();

                     public Microsoft.Extensions.Logging.ILoggingBuilder Other { get; } = new Builder();

                     void M()
                     {
                 """
               + body
               + """

                     }
                 }
                 """;
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenProvidersStayRegisteredAfterWarningLevel()
    {
        return AnalyzerTestRunner.VerifyAsync<LoggingProviderAfterMinimumLevelAnalyzer>(
            Source("""
                           {|E128459:Logging.SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Warning)|};
                   """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenProvidersStayRegisteredAfterErrorLevel()
    {
        return AnalyzerTestRunner.VerifyAsync<LoggingProviderAfterMinimumLevelAnalyzer>(
            Source("""
                           {|E128459:Logging.SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Error)|};
                   """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenProvidersAreClearedOnTheSameBuilder()
    {
        return AnalyzerTestRunner.VerifyAsync<LoggingProviderAfterMinimumLevelAnalyzer>(
            Source("""
                           Logging.ClearProviders();
                           Logging.SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Warning);
                   """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTopLevelStatementsClearTheSameBuilder()
    {
        return AnalyzerTestRunner.VerifyAsync<LoggingProviderAfterMinimumLevelAnalyzer>(
            """
            using Microsoft.Extensions.Logging;
            var builder = new Builder();
            builder.ClearProviders();
            builder.SetMinimumLevel(LogLevel.Warning);
            sealed class Builder : ILoggingBuilder { }

            """ + LoggingStubs,
            options: new AnalyzerTestOptions { OutputKind = OutputKind.ConsoleApplication });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenClearProvidersIsChainedBeforeSetMinimumLevel()
    {
        return AnalyzerTestRunner.VerifyAsync<LoggingProviderAfterMinimumLevelAnalyzer>(
            Source("""
                           Logging.ClearProviders().SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Warning);
                   """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLevelIsInformation()
    {
        return AnalyzerTestRunner.VerifyAsync<LoggingProviderAfterMinimumLevelAnalyzer>(
            Source("""
                           Logging.SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Information);
                   """));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenADifferentBuilderIsCleared()
    {
        return AnalyzerTestRunner.VerifyAsync<LoggingProviderAfterMinimumLevelAnalyzer>(
            Source("""
                           Other.ClearProviders();
                           {|E128459:Logging.SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Warning)|};
                   """));
    }
}
