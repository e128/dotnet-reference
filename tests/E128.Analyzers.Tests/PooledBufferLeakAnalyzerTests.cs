using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class PooledBufferLeakAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenRentedBufferIsNeverReturned()
    {
        return AnalyzerTestRunner.VerifyAsync<PooledBufferLeakAnalyzer>("""
                           using System.Buffers;
                           class C
                           {
                               void M()
                               {
                                   var buffer = {|E128270:ArrayPool<byte>.Shared.Rent(32)|};
                                   buffer[0] = 1;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAssignmentResultIsNeverReturned()
    {
        return AnalyzerTestRunner.VerifyAsync<PooledBufferLeakAnalyzer>("""
                           using System.Buffers;
                           class C
                           {
                               void M()
                               {
                                   byte[] buffer;
                                   buffer = {|E128270:ArrayPool<byte>.Shared.Rent(32)|};
                                   buffer[0] = 1;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForCharArrayPool()
    {
        return AnalyzerTestRunner.VerifyAsync<PooledBufferLeakAnalyzer>("""
                           using System.Buffers;
                           class C
                           {
                               void M()
                               {
                                   var buffer = {|E128270:ArrayPool<char>.Shared.Rent(32)|};
                                   buffer[0] = 'a';
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBufferIsReturnedInFinally()
    {
        return AnalyzerTestRunner.VerifyAsync<PooledBufferLeakAnalyzer>("""
                           using System.Buffers;
                           class C
                           {
                               void M()
                               {
                                   var buffer = ArrayPool<byte>.Shared.Rent(32);
                                   try
                                   {
                                       buffer[0] = 1;
                                   }
                                   finally
                                   {
                                       ArrayPool<byte>.Shared.Return(buffer);
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenBufferIsReturnedDirectly()
    {
        return AnalyzerTestRunner.VerifyAsync<PooledBufferLeakAnalyzer>("""
                           using System.Buffers;
                           class C
                           {
                               void M()
                               {
                                   var buffer = ArrayPool<byte>.Shared.Rent(32);
                                   buffer[0] = 1;
                                   ArrayPool<byte>.Shared.Return(buffer);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenOwnershipMovesToTheCaller()
    {
        return AnalyzerTestRunner.VerifyAsync<PooledBufferLeakAnalyzer>("""
                           using System.Buffers;
                           class C
                           {
                               byte[] M()
                               {
                                   var buffer = ArrayPool<byte>.Shared.Rent(32);
                                   return buffer;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenNestedLocalFunctionReturnsBuffer()
    {
        return AnalyzerTestRunner.VerifyAsync<PooledBufferLeakAnalyzer>("""
                           using System.Buffers;
                           class C
                           {
                               void M()
                               {
                                   var buffer = ArrayPool<byte>.Shared.Rent(32);
                                   Release();
                                   void Release()
                                   {
                                       ArrayPool<byte>.Shared.Return(buffer);
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRentResultIsPassedInline()
    {
        return AnalyzerTestRunner.VerifyAsync<PooledBufferLeakAnalyzer>("""
                           using System.Buffers;
                           class C
                           {
                               void M()
                               {
                                   Consume(ArrayPool<byte>.Shared.Rent(32));
                               }

                               static void Consume(byte[] buffer)
                               {
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRentResultIsStoredInAField()
    {
        return AnalyzerTestRunner.VerifyAsync<PooledBufferLeakAnalyzer>("""
                           using System.Buffers;
                           class C
                           {
                               private byte[] _buffer = new byte[0];

                               void M()
                               {
                                   _buffer = ArrayPool<byte>.Shared.Rent(32);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForCustomPoolType()
    {
        return AnalyzerTestRunner.VerifyAsync<PooledBufferLeakAnalyzer>("""
                           class CustomPool
                           {
                               public static byte[] Rent(int size) => new byte[size];
                           }

                           class C
                           {
                               void M()
                               {
                                   var buffer = CustomPool.Rent(32);
                                   buffer[0] = 1;
                               }
                           }
                           """);
    }
}
