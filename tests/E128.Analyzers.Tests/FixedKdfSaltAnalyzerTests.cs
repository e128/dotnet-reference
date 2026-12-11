using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class FixedKdfSaltAnalyzerTests
{
    private static Task VerifyAsync(string body)
    {
        return AnalyzerTestRunner.VerifyAsync<FixedKdfSaltAnalyzer>(
            "using System.Security.Cryptography;\nusing System.Text;\nclass C\n{\n    void M()\n    {\n"
            + body
            + "\n    }\n}");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ArraySalt_Fires()
    {
        return VerifyAsync(
            "        _ = new Rfc2898DeriveBytes(\"pw\", {|E128349:new byte[] { 1, 2, 3 }|}, 600000, HashAlgorithmName.SHA256);");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task EncodedConstantSalt_Fires()
    {
        return VerifyAsync(
            "        _ = Rfc2898DeriveBytes.Pbkdf2(\"pw\", {|E128349:Encoding.UTF8.GetBytes(\"salt\")|}, 600000, HashAlgorithmName.SHA256, 32);");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task LocalFixedSalt_Fires()
    {
        return VerifyAsync("""
                    var salt = new byte[] { 9, 8, 7 };
                    _ = new Rfc2898DeriveBytes("pw", {|E128349:salt|}, 600000, HashAlgorithmName.SHA256);
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task RandomSalt_IsSilent()
    {
        return VerifyAsync("""
                    var salt = RandomNumberGenerator.GetBytes(16);
                    _ = new Rfc2898DeriveBytes("pw", salt, 600000, HashAlgorithmName.SHA256);
            """);
    }
}
