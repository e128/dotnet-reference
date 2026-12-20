using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class CreatedDisposableOwnershipBranchTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenUsesDoNotTransferOwnership()
    {
        return AnalyzerTestRunner.VerifyAsync<CreatedDisposableNotDisposedAnalyzer>("""
            using System;
            sealed class Resource : IDisposable
            {
                public void Dispose() { }
                public void Dispose(bool disposing) { }
                public void Use() { }
            }
            class C
            {
                void M()
                {
                    var used = {|E128286:new Resource()|};
                    used.Use();
                    var discarded = {|E128286:new Resource()|};
                    _ = (discarded);
                    var wrongOverload = {|E128286:new Resource()|};
                    wrongOverload.Dispose(true);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForConditionalAndCastDisposeCalls()
    {
        return AnalyzerTestRunner.VerifyAsync<CreatedDisposableNotDisposedAnalyzer>("""
            using System;
            sealed class Resource : IDisposable
            {
                public void Dispose() { }
            }
            class C
            {
                void M()
                {
                    var conditional = new Resource();
                    conditional?.Dispose();
                    var cast = new Resource();
                    ((IDisposable)cast).Dispose();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheResourceCreatesAUsingLease()
    {
        return AnalyzerTestRunner.VerifyAsync<CreatedDisposableNotDisposedAnalyzer>("""
            using System;
            sealed class Resource : IDisposable
            {
                public void Dispose() { }
                public IDisposable Lease() => this;
            }
            class C
            {
                void M()
                {
                    var resource = new Resource();
                    using var lease = resource.Lease();
                }
            }
            """);
    }
}
