using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BitConverterByteOrderAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAMultiByteReadHasNoOrder()
    {
        return AnalyzerTestRunner.VerifyAsync<BitConverterByteOrderAnalyzer>("""
                           using System;

                           class C
                           {
                               int M(byte[] bytes)
                               {
                                   return {|E128334:BitConverter.ToInt32(bytes, 0)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAMultiByteWriteHasNoOrder()
    {
        return AnalyzerTestRunner.VerifyAsync<BitConverterByteOrderAnalyzer>("""
                           using System;

                           class C
                           {
                               byte[] M(int value)
                               {
                                   return {|E128334:BitConverter.GetBytes(value)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnEndianBranchEnclosesTheCall()
    {
        return AnalyzerTestRunner.VerifyAsync<BitConverterByteOrderAnalyzer>("""
                           using System;

                           class C
                           {
                               int M(byte[] bytes)
                               {
                                   if (BitConverter.IsLittleEndian)
                                   {
                                       return BitConverter.ToInt32(bytes, 0);
                                   }

                                   return 0;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheWriteUsesASingleByte()
    {
        return AnalyzerTestRunner.VerifyAsync<BitConverterByteOrderAnalyzer>("""
                           using System;

                           class C
                           {
                               byte[] M(bool value)
                               {
                                   return BitConverter.GetBytes(value);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReadNamesTheOrder()
    {
        return AnalyzerTestRunner.VerifyAsync<BitConverterByteOrderAnalyzer>("""
                           using System;
                           using System.Buffers.Binary;

                           class C
                           {
                               int M(byte[] bytes)
                               {
                                   return BinaryPrimitives.ReadInt32LittleEndian(bytes);
                               }
                           }
                           """);
    }
}
