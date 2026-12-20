using System;
using System.Threading.Tasks;
using E128.Analyzers.Design;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RawConfigurationReadBranchCoverageTests
{
    private const string Stub = """
        namespace Microsoft.Extensions.Configuration
        {
            public interface IConfiguration
            {
                string? this[string key] { get; }
            }
        }

        """;

    private const string ConfigurationParameterScopesSource = """
        class Service
        {
            string? Method()
            {
                System.Func<Microsoft.Extensions.Configuration.IConfiguration, string?> parenthesized =
                    (Microsoft.Extensions.Configuration.IConfiguration c) => c["k"];
                System.Func<Microsoft.Extensions.Configuration.IConfiguration, string?> anonymous =
                    delegate (Microsoft.Extensions.Configuration.IConfiguration c) { return c["k"]; };
                string? Local(Microsoft.Extensions.Configuration.IConfiguration c) => c["k"];
                return parenthesized is null || anonymous is null ? null : Local(null!);
            }
        }
        """;

    private const string UnrelatedScopesSource = """
        class Service
        {
            private readonly Microsoft.Extensions.Configuration.IConfiguration _configuration;

            public Service(Microsoft.Extensions.Configuration.IConfiguration configuration)
            {
                _configuration = configuration;
            }

            public string? Property => {|E128338:_configuration["property"]|};

            string? Method()
            {
                System.Func<int, string?> parenthesized = (int i) => {|E128338:_configuration["parenthesized"]|};
                System.Func<string?> anonymous = delegate { return {|E128338:_configuration["anonymous"]|}; };
                System.Func<int, string?> simple = i => {|E128338:_configuration["simple"]|};
                string? Local(int i) => {|E128338:_configuration["local"]|};
                return parenthesized is null || anonymous is null || simple is null ? null : Local(0);
            }
        }
        """;

    private const string TestAttributesSource = """
        sealed class Fact : System.Attribute { }
        sealed class TheoryAttribute : System.Attribute { }
        sealed class UnitTestAttribute : System.Attribute { }
        sealed class DataTestCaseAttribute : System.Attribute { }
        sealed class DataTestMethodAttribute : System.Attribute { }

        class Tests
        {
            private readonly Microsoft.Extensions.Configuration.IConfiguration _configuration;

            public Tests(Microsoft.Extensions.Configuration.IConfiguration configuration)
            {
                _configuration = configuration;
            }

            [Fact]
            public string? M1() => _configuration["a"];

            [Theory]
            public string? M2() => _configuration["b"];

            [UnitTest]
            public string? M3() => _configuration["c"];

            [DataTestCase]
            public string? M4() => _configuration["d"];

            [DataTestMethod]
            public string? M5() => _configuration["e"];

            [System.Obsolete]
            public string? Other() => {|E128338:_configuration["f"]|};
        }
        """;

    private const string CompositionRootsSource = """
        class Startup
        {
            private readonly Microsoft.Extensions.Configuration.IConfiguration _configuration;

            public Startup(Microsoft.Extensions.Configuration.IConfiguration configuration)
            {
                _configuration = configuration;
            }

            public string? Read() => _configuration["a"];
        }

        class ServiceConfiguration
        {
            private readonly Microsoft.Extensions.Configuration.IConfiguration _configuration;

            public ServiceConfiguration(Microsoft.Extensions.Configuration.IConfiguration configuration)
            {
                _configuration = configuration;
            }

            public string? Read() => _configuration["b"];
        }
        """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<RawConfigurationReadAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenLambdaAnonymousMethodOrLocalFunctionDeclaresConfigurationParameter()
    {
        return VerifyAsync(Stub + ConfigurationParameterScopesSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenEnclosingScopeDeclaresNoConfigurationParameter()
    {
        return VerifyAsync(Stub + UnrelatedScopesSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTestAttributeNameMatchesWithoutSuffix()
    {
        return VerifyAsync(Stub + TestAttributesSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTypeIsStartupOrEndsWithConfiguration()
    {
        return VerifyAsync(Stub + CompositionRootsSource);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenReceiverIsNotAConfigurationType()
    {
        return VerifyAsync(Stub + """
            class Service
            {
                string Read(string[] args, System.Collections.Generic.Dictionary<string, string> map)
                {
                    return args[0] + map["key"] + args.Length;
                }
            }

            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_RejectsNullContext()
    {
        _ = Assert.Throws<ArgumentNullException>(static () => new RawConfigurationReadAnalyzer().Initialize(null!));
    }
}
