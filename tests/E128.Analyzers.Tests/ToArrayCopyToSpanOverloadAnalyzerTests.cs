using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ToArrayCopyToSpanOverloadAnalyzerTests
{
    private static Task VerifyAsync(string source)
    {
        return AnalyzerTestRunner.VerifyAsync<ToArrayCopyToSpanOverloadAnalyzer>(source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSha256HashesAReadOnlySpanCopy()
    {
        return VerifyAsync("""
            using System;
            using System.Security.Cryptography;

            class C
            {
                byte[] M(ReadOnlySpan<byte> data)
                {
                    return SHA256.HashData({|E128371:data.ToArray()|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenSha512HashesAReadOnlyMemoryCopy()
    {
        return VerifyAsync("""
            using System;
            using System.Security.Cryptography;

            class C
            {
                byte[] M(ReadOnlyMemory<byte> data)
                {
                    return SHA512.HashData({|E128371:data.ToArray()|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFixedTimeEqualsComparesACopy()
    {
        return VerifyAsync("""
            using System;
            using System.Security.Cryptography;

            class C
            {
                bool M(ReadOnlyMemory<byte> left, byte[] right)
                {
                    return CryptographicOperations.FixedTimeEquals({|E128371:left.ToArray()|}, right);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenToHexStringEncodesALinqCopyOfAnArray()
    {
        return VerifyAsync("""
            using System;
            using System.Linq;

            class C
            {
                string M(byte[] data)
                {
                    return Convert.ToHexString({|E128371:data.ToArray()|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenToBase64StringHasAFormattingArgument()
    {
        return VerifyAsync("""
            using System;

            class C
            {
                string M(ReadOnlySpan<byte> data)
                {
                    return Convert.ToBase64String({|E128371:data.ToArray()|}, Base64FormattingOptions.None);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenToBase64StringUsesTheDefaultFormatting()
    {
        return VerifyAsync("""
            using System;

            class C
            {
                string M(ReadOnlySpan<byte> data)
                {
                    return Convert.ToBase64String({|E128371:data.ToArray()|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenEncodingGetStringDecodesACopy()
    {
        return VerifyAsync("""
            using System;
            using System.Text;

            class C
            {
                string M(ReadOnlySpan<byte> data)
                {
                    return Encoding.UTF8.GetString({|E128371:data.ToArray()|});
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBoundOverloadHasNoSpanSibling()
    {
        return VerifyAsync("""
            using System;
            using System.Text;

            class C
            {
                string M(ReadOnlySpan<byte> data)
                {
                    return Encoding.UTF8.GetString(data.ToArray(), 0, 1);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForAnotherTargetMethod()
    {
        return VerifyAsync("""
            using System;
            using System.Security.Cryptography;

            class C
            {
                byte[] M(ReadOnlySpan<byte> data)
                {
                    return SHA1.HashData(data.ToArray());
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForANonByteElementType()
    {
        return VerifyAsync("""
            using System;
            using System.Text;

            class C
            {
                byte[] M(ReadOnlySpan<char> text)
                {
                    return Encoding.UTF8.GetBytes(text.ToArray());
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCopyIsNotAnArgument()
    {
        return VerifyAsync("""
            using System;
            using System.Security.Cryptography;

            class C
            {
                byte[] M(ReadOnlySpan<byte> data)
                {
                    var copy = data.ToArray();
                    return SHA256.HashData(copy);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCompilationHasNoReadOnlySpan()
    {
        return AnalyzerTestRunner.VerifyAsync<ToArrayCopyToSpanOverloadAnalyzer>(
            """
            using System;
            using System.Linq;

            class C
            {
                string M(byte[] data)
                {
                    return Convert.ToBase64String(data.ToArray());
                }
            }
            """,
            options: new AnalyzerTestOptions { References = ReferenceAssemblies.NetStandard.NetStandard20 });
    }
}
