using System.Linq;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RecordSecretMemberAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPositionalRecordHasSecret()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordSecretMemberAnalyzer>(
            "public sealed record {|E128380:Login|}(string User, string Password);");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenPropertyRecordHasSecret()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordSecretMemberAnalyzer>("""
            public record {|E128380:Credentials|}
            {
                public string User { get; init; } = "";
                public string ClientSecret { get; init; } = "";
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenRecordStructHasSecretByteArray()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordSecretMemberAnalyzer>(
            "public readonly record struct {|E128380:KeyMaterial|}(string Id, byte[] PrivateKey);");
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("Password")]
    [InlineData("ServerPassword")]
    [InlineData("client_secret")]
    [InlineData("AccessToken")]
    [InlineData("SecretAccessKey")]
    [InlineData("API_KEY")]
    [InlineData("apikey")]
    public Task Reports_WhenNameEndsInSecretWord(string name)
    {
        return AnalyzerTestRunner.VerifyAsync<RecordSecretMemberAnalyzer>(
            "#nullable enable\npublic record {|E128380:Holder|}(string? " + name + ");");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRecordOverridesToString()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordSecretMemberAnalyzer>("""
            public record Login(string Password)
            {
                public override string ToString() => "redacted";
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRecordDeclaresPrintMembers()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordSecretMemberAnalyzer>("""
            using System.Text;

            public sealed record Login(string Password)
            {
                private bool PrintMembers(StringBuilder builder) => false;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBaseRecordSealsToString()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordSecretMemberAnalyzer>("""
            public abstract record Base
            {
                public sealed override string ToString() => "base";
            }

            public sealed record Derived(string Password) : Base;
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMemberIsNotPublicOrNotSecretCarrier()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordSecretMemberAnalyzer>("""
            public record Holder
            {
                private string Password { get; init; } = "";
                public static string ApiKey { get; set; } = "";
                public int Token { get; init; }
                public string PasswordHash { get; init; } = "";
                public string SecretName { get; init; } = "";
                public string PageToken { get; init; } = "";
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenBaseRecordHasCustomToStringAndSecret()
    {
        return AnalyzerTestRunner.VerifyAsync<RecordSecretMemberAnalyzer>("""
            public record Base(string Password)
            {
                public virtual string Describe() => "base";
                public override string ToString() => "base";
            }

            public record {|E128380:Derived|}(string User) : Base("x");
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Descriptor_IsAWarningInTheSecurityCategory()
    {
        var descriptor = new RecordSecretMemberAnalyzer().SupportedDiagnostics.Single();

        Assert.Equal("E128380", descriptor.Id);
        Assert.Equal("E128-Security", descriptor.Category);
        Assert.Equal(DiagnosticSeverity.Warning, descriptor.DefaultSeverity);
    }
}
