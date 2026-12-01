using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class WeakSymmetricKeySourceAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheKeyComesFromAtextEncoding()
    {
        return AnalyzerTestRunner.VerifyAsync<WeakSymmetricKeySourceAnalyzer>("""
                                                                              using System.Security.Cryptography;
                                                                              using System.Text;

                                                                              class C
                                                                              {
                                                                                  void Run(Aes aes, string password)
                                                                                  {
                                                                                      [|aes.Key = Encoding.UTF8.GetBytes(password)|];
                                                                                  }
                                                                              }
                                                                              """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheKeyComesFromARandomGenerator()
    {
        return AnalyzerTestRunner.VerifyAsync<WeakSymmetricKeySourceAnalyzer>("""
                                                                              using System.Security.Cryptography;

                                                                              class C
                                                                              {
                                                                                  void Run(Aes aes)
                                                                                  {
                                                                                      aes.Key = RandomNumberGenerator.GetBytes(32);
                                                                                  }
                                                                              }
                                                                              """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheKeyComesFromAKeyDerivation()
    {
        return AnalyzerTestRunner.VerifyAsync<WeakSymmetricKeySourceAnalyzer>("""
                                                                              using System.Security.Cryptography;

                                                                              class C
                                                                              {
                                                                                  void Run(Aes aes, string password, byte[] salt)
                                                                                  {
                                                                                      aes.Key = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
                                                                                  }
                                                                              }
                                                                              """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheKeyIsStagedInALocal()
    {
        return AnalyzerTestRunner.VerifyAsync<WeakSymmetricKeySourceAnalyzer>("""
                                                                              using System.Security.Cryptography;
                                                                              using System.Text;

                                                                              class C
                                                                              {
                                                                                  void Run(Aes aes, string secret)
                                                                                  {
                                                                                      var key = Encoding.UTF8.GetBytes(secret);
                                                                                      [|aes.Key = key|];
                                                                                  }
                                                                              }
                                                                              """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheStagedLocalHoldsRandomBytes()
    {
        return AnalyzerTestRunner.VerifyAsync<WeakSymmetricKeySourceAnalyzer>("""
                                                                              using System.Security.Cryptography;

                                                                              class C
                                                                              {
                                                                                  void Run(Aes aes)
                                                                                  {
                                                                                      var key = RandomNumberGenerator.GetBytes(32);
                                                                                      aes.Key = key;
                                                                                  }
                                                                              }
                                                                              """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenCreateEncryptorTakesAnEncodedKey()
    {
        return AnalyzerTestRunner.VerifyAsync<WeakSymmetricKeySourceAnalyzer>("""
                                                                              using System.Security.Cryptography;
                                                                              using System.Text;

                                                                              class C
                                                                              {
                                                                                  ICryptoTransform Run(Aes aes, string secret, byte[] iv)
                                                                                  {
                                                                                      return [|aes.CreateEncryptor(Encoding.UTF8.GetBytes(secret), iv)|];
                                                                                  }
                                                                              }
                                                                              """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenCreateDecryptorTakesAnEncodedKey()
    {
        return AnalyzerTestRunner.VerifyAsync<WeakSymmetricKeySourceAnalyzer>("""
                                                                              using System.Security.Cryptography;
                                                                              using System.Text;

                                                                              class C
                                                                              {
                                                                                  ICryptoTransform Run(Aes aes, string secret, byte[] iv)
                                                                                  {
                                                                                      return [|aes.CreateDecryptor(Encoding.ASCII.GetBytes(secret), iv)|];
                                                                                  }
                                                                              }
                                                                              """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCreateEncryptorTakesAGeneratedKey()
    {
        return AnalyzerTestRunner.VerifyAsync<WeakSymmetricKeySourceAnalyzer>("""
                                                                              using System.Security.Cryptography;

                                                                              class C
                                                                              {
                                                                                  ICryptoTransform Run(Aes aes, byte[] iv)
                                                                                  {
                                                                                      return aes.CreateEncryptor(RandomNumberGenerator.GetBytes(32), iv);
                                                                                  }
                                                                              }
                                                                              """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnObjectInitializerSetsTheKey()
    {
        return AnalyzerTestRunner.VerifyAsync<WeakSymmetricKeySourceAnalyzer>("""
                                                                              using System.Security.Cryptography;
                                                                              using System.Text;

                                                                              class C
                                                                              {
                                                                                  Aes Run(string secret)
                                                                                  {
                                                                                      return new AesCryptoServiceProvider { [|Key = Encoding.UTF8.GetBytes(secret)|] };
                                                                                  }
                                                                              }
                                                                              """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheReceiverIsAnEncodingInstance()
    {
        return AnalyzerTestRunner.VerifyAsync<WeakSymmetricKeySourceAnalyzer>("""
                                                                              using System.Security.Cryptography;
                                                                              using System.Text;

                                                                              class C
                                                                              {
                                                                                  void Run(Aes aes, string secret)
                                                                                  {
                                                                                      [|aes.Key = new UTF8Encoding().GetBytes(secret)|];
                                                                                  }
                                                                              }
                                                                              """);
    }
}
