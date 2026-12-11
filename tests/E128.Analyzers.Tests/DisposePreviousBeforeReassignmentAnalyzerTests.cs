using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DisposePreviousBeforeReassignmentAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_FileFactoryFieldReassignment()
    {
        return AnalyzerTestRunner.VerifyAsync<DisposePreviousBeforeReassignmentAnalyzer>("""
            using System;
            using System.IO;
            sealed class C : IDisposable
            {
                private FileStream stream = File.OpenRead("file.txt");
                public void Update(string name)
                {
                    {|E128359:this.stream = File.OpenRead(name)|};
                }
                public void Dispose() => this.stream.Dispose();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ObjectCreationFieldReassignment()
    {
        return AnalyzerTestRunner.VerifyAsync<DisposePreviousBeforeReassignmentAnalyzer>("""
            using System;
            using System.IO;
            sealed class C : IDisposable
            {
                private FileStream stream = new FileStream("file.txt", FileMode.Open);
                public void Update(string name)
                {
                    {|E128359:this.stream = new FileStream(name, FileMode.Open)|};
                }
                public void Dispose() => this.stream.Dispose();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ImplicitReceiver()
    {
        return AnalyzerTestRunner.VerifyAsync<DisposePreviousBeforeReassignmentAnalyzer>("""
            using System;
            using System.IO;
            sealed class C : IDisposable
            {
                private Stream stream = new MemoryStream();
                public void Dispose() => stream.Dispose();
                public void Reset()
                {
                    {|E128359:this.stream = File.OpenRead("x")|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForLocalReassignment()
    {
        return AnalyzerTestRunner.VerifyAsync<DisposePreviousBeforeReassignmentAnalyzer>("""
            using System.IO;
            class C
            {
                public void M()
                {
                    Stream stream = new MemoryStream();
                    stream = new MemoryStream();
                    stream.Dispose();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenThePreviousValueIsDisposedFirst()
    {
        return AnalyzerTestRunner.VerifyAsync<DisposePreviousBeforeReassignmentAnalyzer>("""
            using System;
            using System.IO;
            sealed class C : IDisposable
            {
                private FileStream stream = File.OpenRead("file.txt");
                public void Update(string name)
                {
                    this.stream?.Dispose();
                    this.stream = File.OpenRead(name);
                }
                public void Dispose() => this.stream.Dispose();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_InConstructorAndDisposeMethod()
    {
        return AnalyzerTestRunner.VerifyAsync<DisposePreviousBeforeReassignmentAnalyzer>("""
            using System;
            using System.IO;
            sealed class C : IDisposable
            {
                private Stream stream = new MemoryStream();
                public C(string name)
                {
                    this.stream = File.OpenRead(name);
                }
                public void Dispose()
                {
                    this.stream = new MemoryStream();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForInjectedValuePublicFieldAndStaticField()
    {
        return AnalyzerTestRunner.VerifyAsync<DisposePreviousBeforeReassignmentAnalyzer>("""
            using System;
            using System.IO;
            sealed class C : IDisposable
            {
                private static Stream shared = new MemoryStream();
                public Stream Exposed = new MemoryStream();
                private Stream stream;
                public C(Stream stream) => this.stream = stream;
                public static void ResetShared() => shared = new MemoryStream();
                public void Reset()
                {
                    this.Exposed = new MemoryStream();
                    this.stream = new MemoryStream();
                }
                public void Dispose()
                {
                    this.Exposed.Dispose();
                    this.stream.Dispose();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAHelperOrEarlierReadMayReleaseTheValue()
    {
        return AnalyzerTestRunner.VerifyAsync<DisposePreviousBeforeReassignmentAnalyzer>("""
            using System;
            using System.IO;
            sealed class C : IDisposable
            {
                private Stream stream = new MemoryStream();
                public void ResetThroughHelper()
                {
                    this.Release();
                    this.stream = new MemoryStream();
                }
                public void Swap()
                {
                    var old = this.stream;
                    this.stream = new MemoryStream();
                    old.Dispose();
                }
                private void Release() => this.stream.Dispose();
                public void Dispose() => this.stream.Dispose();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheFieldIsPassedByRef()
    {
        return AnalyzerTestRunner.VerifyAsync<DisposePreviousBeforeReassignmentAnalyzer>("""
            using System;
            using System.IO;
            using System.Threading;
            sealed class C : IDisposable
            {
                private Stream stream = new MemoryStream();
                public void Swap() => Interlocked.Exchange(ref this.stream, new MemoryStream())?.Dispose();
                public void Reset() => this.stream = new MemoryStream();
                public void Dispose() => this.stream.Dispose();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForGeneratedCode()
    {
        return AnalyzerTestRunner.VerifyAsync<DisposePreviousBeforeReassignmentAnalyzer>("""
            // <auto-generated/>
            using System;
            using System.IO;
            sealed class C : IDisposable
            {
                private Stream stream = new MemoryStream();
                public void Reset() => this.stream = new MemoryStream();
                public void Dispose() => this.stream.Dispose();
            }
            """);
    }
}
