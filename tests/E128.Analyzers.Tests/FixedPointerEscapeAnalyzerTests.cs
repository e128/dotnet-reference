using System.Threading.Tasks;
using E128.Analyzers.Unsafe;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class FixedPointerEscapeAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<FixedPointerEscapeAnalyzer>(code, options: new AnalyzerTestOptions { AllowUnsafe = true });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ReturnedPointer()
    {
        return VerifyAsync("""
            unsafe class C
            {
                byte* M(byte[] data)
                {
                    fixed (byte* p = data)
                    {
                        return {|E128370:p|};
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ReturnedSpanBuiltFromPointer()
    {
        return VerifyAsync("""
            using System;
            unsafe class C
            {
                Span<byte> M(byte[] data)
                {
                    fixed (byte* p = data)
                    {
                        return {|E128370:new Span<byte>(p, 4)|};
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ReturnedReadOnlySpanBuiltFromPointer()
    {
        return VerifyAsync("""
            using System;
            unsafe class C
            {
                ReadOnlySpan<byte> M(byte[] data)
                {
                    fixed (byte* p = data)
                    {
                        return {|E128370:new ReadOnlySpan<byte>(p, 4)|};
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_PointerAssignedToField()
    {
        return VerifyAsync("""
            unsafe class C
            {
                byte* _saved;

                void M(byte[] data)
                {
                    fixed (byte* p = data)
                    {
                        _saved = {|E128370:p|};
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_PointerAssignedToOuterLocal()
    {
        return VerifyAsync("""
            unsafe class C
            {
                byte* M(byte[] data)
                {
                    byte* saved = null;
                    fixed (byte* p = data)
                    {
                        saved = {|E128370:p|};
                    }

                    return saved;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_PointerUsedInsideBlock()
    {
        return VerifyAsync("""
            unsafe class C
            {
                void M(byte[] data)
                {
                    fixed (byte* p = data)
                    {
                        *p = 1;
                        byte* q = p;
                        *q = 2;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_DereferenceCopiedToValue()
    {
        return VerifyAsync("""
            unsafe class C
            {
                byte M(byte[] data)
                {
                    byte value;
                    fixed (byte* p = data)
                    {
                        value = *p;
                    }

                    return value;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_ReturnedDereference()
    {
        return VerifyAsync("""
            unsafe class C
            {
                byte M(byte[] data)
                {
                    fixed (byte* p = data)
                    {
                        return *p;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_SpanBuiltFromArray()
    {
        return VerifyAsync("""
            using System;
            unsafe class C
            {
                Span<byte> M(byte[] data)
                {
                    fixed (byte* p = data)
                    {
                        *p = 1;
                    }

                    return new Span<byte>(data, 0, 4);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_PointerAssignedToLocalInsideBlock()
    {
        return VerifyAsync("""
            unsafe class C
            {
                void M(byte[] data)
                {
                    fixed (byte* p = data)
                    {
                        byte* inner;
                        inner = p;
                        *inner = 3;
                    }
                }
            }
            """);
    }
}
