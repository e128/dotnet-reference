using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DisposePreviousMethodBranchTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForAPropertySetterAndAnUnrelatedDisposeOverload()
    {
        return AnalyzerTestRunner.VerifyAsync<DisposePreviousBeforeReassignmentAnalyzer>("""
            using System.IO;
            sealed class C
            {
                private Stream _stream = new MemoryStream();
                public int Value
                {
                    set { {|E128359:_stream = new MemoryStream()|}; }
                }
                public void Dispose(int count)
                {
                    {|E128359:_stream = new MemoryStream()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_InExplicitDisposeAndBooleanDisposeMethods()
    {
        return AnalyzerTestRunner.VerifyAsync<DisposePreviousBeforeReassignmentAnalyzer>("""
            using System;
            using System.IO;
            sealed class C : IDisposable
            {
                private Stream _stream = new MemoryStream();
                void IDisposable.Dispose()
                {
                    _stream = new MemoryStream();
                }
                private void Dispose(bool disposing)
                {
                    _stream = new MemoryStream();
                }
            }
            """);
    }
}
