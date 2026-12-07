using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class GrpcDetailedErrorsAnalyzerTests
{
    private const string Stub = """
                                using Grpc.AspNetCore.Server;

                                namespace Grpc.AspNetCore.Server
                                {
                                    public class GrpcServiceOptions
                                    {
                                        public bool EnableDetailedErrors { get; set; }
                                    }
                                }
                                """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<GrpcDetailedErrorsAnalyzer>(Stub + "\n" + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheInitializerEnablesDetailedErrors()
    {
        return VerifyAsync("""


                           class C
                           {
                               GrpcServiceOptions Create() => new GrpcServiceOptions
                               {
                                   {|E128294:EnableDetailedErrors = true|}
                               };
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheAssignmentEnablesDetailedErrors()
    {
        return VerifyAsync("""


                           class C
                           {
                               void M(GrpcServiceOptions options)
                               {
                                   {|E128294:options.EnableDetailedErrors = true|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenDetailedErrorsAreDisabled()
    {
        return VerifyAsync("""


                           class C
                           {
                               void M(GrpcServiceOptions options)
                               {
                                   options.EnableDetailedErrors = false;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheValueIsNotConstant()
    {
        return VerifyAsync("""


                           class C
                           {
                               void M(GrpcServiceOptions options, bool enabled)
                               {
                                   options.EnableDetailedErrors = enabled;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForAUserTypeWithTheSameProperty()
    {
        return VerifyAsync("""
                           class GrpcServiceOptions
                           {
                               public bool EnableDetailedErrors { get; set; }
                           }

                           class C
                           {
                               void M(GrpcServiceOptions options)
                               {
                                   options.EnableDetailedErrors = true;
                               }
                           }
                           """);
    }
}
