using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class LoggingProviderAfterMinimumLevelBranchCoverageTests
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

                 public class Builder : Microsoft.Extensions.Logging.ILoggingBuilder
                 {
                 }

                 public static class Helpers
                 {
                     public static Microsoft.Extensions.Logging.ILoggingBuilder ClearProviders(
                         Microsoft.Extensions.Logging.ILoggingBuilder builder) => builder;
                 }

                 public static class BuilderExtensions
                 {
                     public static Builder SetMinimumLevel(this Builder builder, Microsoft.Extensions.Logging.LogLevel level) => builder;
                 }

                 class C
                 {
                     public Microsoft.Extensions.Logging.ILoggingBuilder Logging { get; } = new Builder();

                     public Microsoft.Extensions.Logging.ILoggingBuilder Other { get; } = new Builder();

                     void ClearProviders()
                     {
                     }

                     void M()
                     {
                 """
               + body
               + """

                     }
                 }
                 """;
    }

    private static Task VerifyAsync(string body)
    {
        return AnalyzerTestRunner.VerifyAsync<LoggingProviderAfterMinimumLevelAnalyzer>(Source(body));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLevelIsNotAConstant()
    {
        return VerifyAsync("""
                           var level = Microsoft.Extensions.Logging.LogLevel.Warning;
                           Logging.SetMinimumLevel(level);
                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSetMinimumLevelIsAStaticCall()
    {
        return VerifyAsync("""
                           Microsoft.Extensions.Logging.LoggingBuilderExtensions.SetMinimumLevel(
                               Logging,
                               Microsoft.Extensions.Logging.LogLevel.Warning);
                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenSetMinimumLevelIsACustomExtensionMethod()
    {
        return VerifyAsync("""
                           var builder = new Builder();
                           builder.SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Warning);
                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnUnrelatedInvocationSitsInScope()
    {
        return VerifyAsync("""
                           Logging.ToString();
                           {|E128459:Logging.SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Warning)|};
                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenALocalClearProvidersMethodIsCalled()
    {
        return VerifyAsync("""
                           ClearProviders();
                           {|E128459:Logging.SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Warning)|};
                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenClearProvidersIsANonExtensionStaticCall()
    {
        return VerifyAsync("""
                           Helpers.ClearProviders(Logging);
                           {|E128459:Logging.SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Warning)|};
                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenParenthesizedBuilderReceiversMatch()
    {
        return VerifyAsync("""
                           ((Logging)).ClearProviders();
                           ((Logging)).SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Warning);
                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenParenthesizedAndBareBuildersDiffer()
    {
        return VerifyAsync("""
                           (Logging).ClearProviders();
                           {|E128459:(Other).SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Warning)|};
                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenMemberAccessClearTargetsAnotherBuilder()
    {
        return VerifyAsync("""
                           this.Logging.ClearProviders();
                           {|E128459:this.Other.SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Warning)|};
                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenMemberAccessAndBareBuildersDiffer()
    {
        return VerifyAsync("""
                           this.Logging.ClearProviders();
                           {|E128459:Logging.SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Warning)|};
                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenABareBuilderTargetsAMixedReceiver()
    {
        return VerifyAsync("""
                           Logging.ClearProviders();
                           {|E128459:this.Logging.SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Warning)|};
                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnIdentifierClearTargetsAShadowedLocal()
    {
        return VerifyAsync("""
                           {
                               var Logging = new Builder();
                               Logging.ClearProviders();
                           }

                           {|E128459:Logging.SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Warning)|};
                   """);
    }
}
