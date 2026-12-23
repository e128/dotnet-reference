using System;
using System.Threading.Tasks;
using E128.Analyzers.Security;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraUnzeroedSecretBufferTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<UnzeroedSecretBufferAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_ThrowsForNullContext()
    {
        _ = Assert.Throws<ArgumentNullException>(static () => new UnzeroedSecretBufferAnalyzer().Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenKeyIsUsedInsideALambda()
    {
        return VerifyAsync("""
            using System;
            using System.Security.Cryptography;

            class C
            {
                byte[] M(byte[] data)
                {
                    var key = RandomNumberGenerator.GetBytes(32);
                    Func<byte[], byte[]> make = value => HMACSHA256.HashData(key, value);
                    return make(data);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenKeyIsUsedInsideALocalFunction()
    {
        return VerifyAsync("""
            using System.Security.Cryptography;

            class C
            {
                byte[] M(byte[] data)
                {
                    var key = RandomNumberGenerator.GetBytes(32);
                    byte[] Hash(byte[] value) => HMACSHA256.HashData(key, value);
                    return Hash(data);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenKeyMutatesAnElement()
    {
        return VerifyAsync("""
            using System.Security.Cryptography;

            class C
            {
                byte[] M(byte[] data)
                {
                    var key = RandomNumberGenerator.GetBytes(32);
                    key[0] = 0;
                    return HMACSHA256.HashData(key, data);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenKeyConvertsThroughACustomOperatorOrMemoryView()
    {
        return VerifyAsync("""
            using System;
            using System.Security.Cryptography;

            readonly struct SecretView
            {
                public static implicit operator SecretView(byte[] value) => default;
            }

            class C
            {
                static void Consume(SecretView key) { }

                byte[] M(byte[] data)
                {
                    var key = RandomNumberGenerator.GetBytes(32);
                    Consume(key);
                    System.ReadOnlySpan<byte> span = key.AsMemory().Span;
                    return HMACSHA256.HashData(span, data);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenKeyIsReadThroughUnsupportedPropertyOrConditionalShape()
    {
        return VerifyAsync("""
            using System.Security.Cryptography;

            class C
            {
                byte[] M(byte[] data, bool flag)
                {
                    var key = RandomNumberGenerator.GetBytes(32);
                    _ = key.Rank;
                    _ = key.Clone();
                    var selected = flag ? key : data;
                    return HMACSHA256.HashData(selected, data);
                }
            }
            """);
    }
}
