using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class UseAfterDisposeMemoryStreamBranchTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForDocumentedMemoryStreamCallsAfterDispose()
    {
        return AnalyzerTestRunner.VerifyAsync<UseAfterDisposeAnalyzer>("""
            using System.IO;
            sealed class Derived : MemoryStream { }
            class C
            {
                void M()
                {
                    var stream = new Derived();
                    stream.Dispose();
                    var copy = stream.ToArray();
                    var buffer = stream.GetBuffer();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForAnUnrelatedToArrayAndACollectionArgumentMemberRead()
    {
        return AnalyzerTestRunner.VerifyAsync<UseAfterDisposeAnalyzer>("""
            using System;
            using System.Collections.Generic;
            sealed class Resource : IDisposable
            {
                public int Value => 1;
                public byte[] ToArray() => Array.Empty<byte>();
                public void Dispose() { }
            }
            class C
            {
                void Array()
                {
                    var resource = new Resource();
                    resource.Dispose();
                    var copy = {|E128162:resource|}.ToArray();
                }
                void Remove(List<int> values)
                {
                    var resource = new Resource();
                    resource.Dispose();
                    values.Remove({|E128162:resource|}.Value);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRemovingTheDisposedObjectFromACollection()
    {
        return AnalyzerTestRunner.VerifyAsync<UseAfterDisposeAnalyzer>("""
            using System;
            using System.Collections.Generic;
            sealed class Resource : IDisposable
            {
                public void Dispose() { }
            }
            class C
            {
                void M(List<Resource> values)
                {
                    var resource = new Resource();
                    resource.Dispose();
                    values.Remove((resource));
                }
            }
            """);
    }
}
