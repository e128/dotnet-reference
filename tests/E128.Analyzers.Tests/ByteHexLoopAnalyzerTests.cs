using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ByteHexLoopAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAForeachAppendsEachByteAsUppercaseHex()
    {
        return AnalyzerTestRunner.VerifyAsync<ByteHexLoopAnalyzer>("""
                           using System.Text;

                           class C
                           {
                               string ToHex(byte[] bytes)
                               {
                                   var sb = new StringBuilder(bytes.Length * 2);
                                   {|E128477:foreach|} (byte b in bytes)
                                   {
                                       sb.Append(b.ToString("X2"));
                                   }

                                   return sb.ToString();
                               }
                           }
                           """, options: new AnalyzerTestOptions { MessageArguments = [["X2", "Convert.ToHexString"]] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnIndexedForAppendsEachByteAsLowercaseHex()
    {
        return AnalyzerTestRunner.VerifyAsync<ByteHexLoopAnalyzer>("""
                           using System.Text;

                           class C
                           {
                               string ToHex(byte[] data)
                               {
                                   var sb = new StringBuilder();
                                   {|E128477:for|} (int i = 0; i < data.Length; i++)
                                       sb.Append(data[i].ToString("x2"));

                                   return sb.ToString();
                               }
                           }
                           """, options: new AnalyzerTestOptions { MessageArguments = [["x2", "Convert.ToHexStringLower"]] });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheBufferIsASpan()
    {
        return AnalyzerTestRunner.VerifyAsync<ByteHexLoopAnalyzer>("""
                           using System;
                           using System.Text;

                           class C
                           {
                               private const string Format = "x2";

                               void Append(StringBuilder sb, ReadOnlySpan<byte> source, Span<byte> scratch)
                               {
                                   {|E128477:foreach|} (var b in source)
                                   {
                                       sb.Append(b.ToString(Format));
                                   }

                                   {|E128477:for|} (var i = 0; i < scratch.Length; i++)
                                   {
                                       sb.Append(scratch[i].ToString("X2"));
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLoopDoesMoreThanAppendTheHexByte()
    {
        return AnalyzerTestRunner.VerifyAsync<ByteHexLoopAnalyzer>("""
                           using System.Text;

                           class C
                           {
                               void Append(StringBuilder sb, byte[] bytes, byte other)
                               {
                                   foreach (var b in bytes)
                                   {
                                       sb.Append(b.ToString("x2"));
                                       sb.Append(':');
                                   }

                                   foreach (var b in bytes)
                                   {
                                       sb.Append(@"\" + b.ToString("x2"));
                                   }

                                   foreach (var b in bytes)
                                   {
                                       sb.Append(other.ToString("x2"));
                                   }

                                   foreach (var b in bytes)
                                   {
                                       sb.Append(b.ToString("x4"));
                                   }

                                   foreach (var b in bytes)
                                   {
                                       sb.Append(b.ToString());
                                   }

                                   foreach (var b in bytes)
                                   {
                                       _ = b.ToString("x2");
                                   }

                                   foreach (var b in bytes)
                                   {
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLoopDoesNotCoverAWholeByteBuffer()
    {
        return AnalyzerTestRunner.VerifyAsync<ByteHexLoopAnalyzer>("""
                           using System.Collections.Generic;
                           using System.Text;

                           class C
                           {
                               void Append(StringBuilder sb, byte[] data, byte[] other, List<byte> list, int[] numbers)
                               {
                                   for (var i = 0; i < data.Length - 1; i++)
                                   {
                                       sb.Append(data[i].ToString("x2"));
                                   }

                                   for (var i = 0; i < other.Length; i++)
                                   {
                                       sb.Append(data[i].ToString("x2"));
                                   }

                                   for (var i = 0; i < data.Length; i++)
                                   {
                                       sb.Append(data[0].ToString("x2"));
                                   }

                                   for (var i = 0; i < list.Count; i++)
                                   {
                                       sb.Append(list[i].ToString("x2"));
                                   }

                                   foreach (var b in list)
                                   {
                                       sb.Append(b.ToString("x2"));
                                   }

                                   foreach (var n in numbers)
                                   {
                                       sb.Append(n.ToString("x2"));
                                   }

                                   foreach (int n in data)
                                   {
                                       sb.Append(n.ToString("x2"));
                                   }

                                   for (var i = 0; i < Get().Length; i++)
                                   {
                                       sb.Append(data[i].ToString("x2"));
                                   }
                               }

                               static byte[] Get() => new byte[1];
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBuilderVariesByByte()
    {
        return AnalyzerTestRunner.VerifyAsync<ByteHexLoopAnalyzer>("""
                           using System.Text;

                           class C
                           {
                               void Append(StringBuilder[] builders, byte[] bytes)
                               {
                                   foreach (var b in bytes)
                                   {
                                       builders[b % 2].Append(b.ToString("x2"));
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReceiverIsNotAStringBuilder()
    {
        return AnalyzerTestRunner.VerifyAsync<ByteHexLoopAnalyzer>("""
                           using System.Collections.Generic;

                           class C
                           {
                               void Append(List<string> parts, byte[] bytes)
                               {
                                   foreach (var b in bytes)
                                   {
                                       parts.Add(b.ToString("x2"));
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenConvertHasNoHexEncoder()
    {
        return AnalyzerTestRunner.VerifyAsync<ByteHexLoopAnalyzer>("""
                           using System.Text;

                           class C
                           {
                               void Append(StringBuilder sb, byte[] bytes)
                               {
                                   foreach (var b in bytes)
                                   {
                                       sb.Append(b.ToString("X2"));
                                   }
                               }
                           }
                           """, options: new AnalyzerTestOptions { References = ReferenceAssemblies.NetStandard.NetStandard20 });
    }
}
