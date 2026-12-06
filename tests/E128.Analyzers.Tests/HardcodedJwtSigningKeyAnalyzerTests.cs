using System.Threading.Tasks;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class HardcodedJwtSigningKeyAnalyzerTests
{
    private static readonly AnalyzerTestOptions Options =
        new() { Sources = [TestStubs.IdentityModelTokensSigning] };

    private const string Usings = """
                                  using System;
                                  using System.Text;
                                  using Microsoft.IdentityModel.Tokens;

                                  """;

    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<HardcodedJwtSigningKeyAnalyzer>(
            Usings + code,
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheKeyComesFromAStringLiteral()
    {
        return VerifyAsync("""
                           class Keys
                           {
                               SecurityKey Create() =>
                                   {|E128282:new SymmetricSecurityKey(Encoding.UTF8.GetBytes("FAKE-TEST-KEY-not-a-real-secret-111111"))|};
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheKeyComesFromAConstant()
    {
        return VerifyAsync("""
                           class Keys
                           {
                               private const string FakeKey = "FAKE-TEST-KEY-not-a-real-secret-222222";

                               SecurityKey Create() =>
                                   {|E128282:new SymmetricSecurityKey(Encoding.ASCII.GetBytes(FakeKey))|};
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheKeyComesFromABase64Literal()
    {
        return VerifyAsync("""
                           class Keys
                           {
                               SecurityKey Create() =>
                                   {|E128282:new SymmetricSecurityKey(Convert.FromBase64String("RkFLRS1URVNULUtFWQ=="))|};
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheKeyComesFromAByteArrayOrUtf8Literal()
    {
        return VerifyAsync("""
                           class Keys
                           {
                               SecurityKey A() =>
                                   {|E128282:new SymmetricSecurityKey(new byte[] { 1, 2, 3, 4 })|};

                               SecurityKey B() =>
                                   {|E128282:new SymmetricSecurityKey("FAKE-TEST-KEY"u8.ToArray())|};
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheKeyPassesThroughALocalOrReadonlyField()
    {
        return VerifyAsync("""
                           class Keys
                           {
                               private static readonly string ReadonlyKey = "FAKE-TEST-KEY-not-a-real-secret-333333";

                               SecurityKey A()
                               {
                                   var secret = "FAKE-TEST-KEY-not-a-real-secret-444444";
                                   var bytes = Encoding.UTF8.GetBytes(secret);
                                   return {|E128282:new SymmetricSecurityKey(bytes)|};
                               }

                               SecurityKey B() =>
                                   {|E128282:new SymmetricSecurityKey(Encoding.UTF8.GetBytes(ReadonlyKey))|};
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsReassigned()
    {
        return VerifyAsync("""
                           class Keys
                           {
                               SecurityKey Create(string fromConfig, bool production)
                               {
                                   var secret = "FAKE-TEST-KEY-dev-only";
                                   if (production)
                                   {
                                       secret = fromConfig;
                                   }

                                   return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheFieldIsMutable()
    {
        return VerifyAsync("""
                           class Keys
                           {
                               private static string mutableKey = "FAKE-TEST-KEY-default";

                               SecurityKey Create() =>
                                   new SymmetricSecurityKey(Encoding.UTF8.GetBytes(mutableKey));
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheKeyComesFromElsewhere()
    {
        return VerifyAsync("""
                           class Keys
                           {
                               SecurityKey A(string keyFromSecretStore) =>
                                   new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyFromSecretStore));

                               SecurityKey B(byte[] keyBytes) => new SymmetricSecurityKey(keyBytes);
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReadonlyFieldIsInAnotherFile()
    {
        return AnalyzerTestRunner.VerifyAsync<HardcodedJwtSigningKeyAnalyzer>(
            Usings + """
                     class Keys
                     {
                         SecurityKey Create() =>
                             new SymmetricSecurityKey(Encoding.UTF8.GetBytes(OtherKeys.ReadonlyKey));
                     }
                     """,
            options: new AnalyzerTestOptions
            {
                Sources =
                [
                    TestStubs.IdentityModelTokensSigning,
                    """
                    public static class OtherKeys
                    {
                        public static readonly string ReadonlyKey = "FAKE-TEST-KEY-not-a-real-secret-555555";
                    }
                    """
                ]
            });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCompilationHasNoSigningType()
    {
        return AnalyzerTestRunner.VerifyAsync<HardcodedJwtSigningKeyAnalyzer>(
            """
            class Keys
            {
                object Create() => new SymmetricSecurityKey(new byte[] { 1, 2, 3 });
            }
            """,
            options: new AnalyzerTestOptions { CompilerDiagnostics = CompilerDiagnostics.None });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCompilationIsATestProject()
    {
        return AnalyzerTestRunner.VerifyAsync<HardcodedJwtSigningKeyAnalyzer>(
            Usings + """
                     class Keys
                     {
                         [Xunit.Fact]
                         void T()
                         {
                             _ = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("FAKE-TEST-KEY"));
                         }
                     }
                     """,
            options: new AnalyzerTestOptions
            {
                Sources = [TestStubs.IdentityModelTokensSigning],
                AdditionalReferences = [MetadataReference.CreateFromFile(typeof(FactAttribute).Assembly.Location)]
            });
    }
}
