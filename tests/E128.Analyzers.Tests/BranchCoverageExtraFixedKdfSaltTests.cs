using System;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraFixedKdfSaltTests
{
    private static Task VerifyAsync(string body, string members = "", CompilerDiagnostics? diagnostics = null)
    {
        var source = "using System.Security.Cryptography;\nusing System.Text;\nclass C\n{\n"
                     + members
                     + "\n    void M()\n    {\n"
                     + body
                     + "\n    }\n}";
        return AnalyzerTestRunner.VerifyAsync<FixedKdfSaltAnalyzer>(
            source,
            options: diagnostics is null
                ? null
                : new AnalyzerTestOptions { CompilerDiagnostics = diagnostics });
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new FixedKdfSaltAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForTheSaltSizeConstructor()
    {
        return VerifyAsync("        _ = new Rfc2898DeriveBytes(\"pw\", 16);");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheArrayHasNoInitializer()
    {
        return VerifyAsync("        _ = new Rfc2898DeriveBytes(\"pw\", new byte[4], 600000, HashAlgorithmName.SHA256);");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheDecoderCallHasTooManyArguments()
    {
        return VerifyAsync("        _ = new Rfc2898DeriveBytes(\"pw\", Encoding.UTF8.GetBytes(\"salt\", 0, 3), 600000, HashAlgorithmName.SHA256);");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheDecoderArgumentIsNotConstant()
    {
        return VerifyAsync("""
                string text = "salt";
                _ = new Rfc2898DeriveBytes("pw", Encoding.UTF8.GetBytes(text), 600000, HashAlgorithmName.SHA256);
                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheInvokedMethodIsNotADecoder()
    {
        return VerifyAsync("""
                byte[] Make(string value) => new byte[] { 1 };
                _ = new Rfc2898DeriveBytes("pw", Make("salt"), 600000, HashAlgorithmName.SHA256);
                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheDecoderCallIsUnresolved()
    {
        return VerifyAsync(
            "        byte[] salt = Missing(\"salt\");\n        _ = new Rfc2898DeriveBytes(\"pw\", salt, 600000, HashAlgorithmName.SHA256);",
            diagnostics: CompilerDiagnostics.None);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSaltIsAParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<FixedKdfSaltAnalyzer>(
            """
            using System.Security.Cryptography;
            class C
            {
                void M(byte[] salt)
                {
                    _ = new Rfc2898DeriveBytes("pw", salt, 600000, HashAlgorithmName.SHA256);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalHasNoInitializer()
    {
        return VerifyAsync("""
                byte[] salt;
                salt = new byte[] { 1, 2, 3 };
                _ = new Rfc2898DeriveBytes("pw", salt, 600000, HashAlgorithmName.SHA256);
                """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheFieldIsDeclaredInAnotherSourceFile()
    {
        return AnalyzerTestRunner.VerifyAsync<FixedKdfSaltAnalyzer>(
            """
            using System.Security.Cryptography;
            partial class C
            {
                void M()
                {
                    _ = new Rfc2898DeriveBytes("pw", Salt, 600000, HashAlgorithmName.SHA256);
                }
            }
            """,
            options: new AnalyzerTestOptions
            {
                Sources =
                [
                    """
                    partial class C
                    {
                        public static readonly byte[] Salt = new byte[] { 1, 2, 3 };
                    }
                    """,
                ],
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fires_ForAHexStringConstantDecoder()
    {
        return VerifyAsync(
            "        _ = new Rfc2898DeriveBytes(\"pw\", {|E128349:System.Convert.FromHexString(\"0102\")|}, 600000, HashAlgorithmName.SHA256);");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fires_ForABase64StringConstantDecoder()
    {
        return VerifyAsync(
            "        _ = new Rfc2898DeriveBytes(\"pw\", {|E128349:System.Convert.FromBase64String(\"AQID\")|}, 600000, HashAlgorithmName.SHA256);");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fires_ForAnImplicitArrayInitializer()
    {
        return VerifyAsync(
            "        _ = new Rfc2898DeriveBytes(\"pw\", {|E128349:new[] { (byte)1, (byte)2, (byte)3 }|}, 600000, HashAlgorithmName.SHA256);");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fires_ForAStaticReadonlyFieldInTheSameFile()
    {
        return VerifyAsync(
            "        _ = new Rfc2898DeriveBytes(\"pw\", {|E128349:Salt|}, 600000, HashAlgorithmName.SHA256);",
            members: """
                         private static readonly byte[] Salt = new byte[] { 1, 2, 3 };
                     """);
    }
}
