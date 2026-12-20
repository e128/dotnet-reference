using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RetainedMemoryAliasBranchTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForAnExistingOwnerAndAnUnbracedUsingBody()
    {
        return AnalyzerTestRunner.VerifyAsync<RetainedMemoryAfterDisposeAnalyzer>("""
            using System;
            using System.Buffers;
            class C
            {
                void M(IMemoryOwner<byte> owner)
                {
                    Memory<byte> retained;
                    using (owner)
                        retained = (owner.Memory.Slice(1));
                    Consume({|E128260:retained|});
                }
                void Consume(Memory<byte> value) { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAnUnconditionalAssignmentReplacesTheAlias()
    {
        return AnalyzerTestRunner.VerifyAsync<RetainedMemoryAfterDisposeAnalyzer>("""
            using System;
            using System.Buffers;
            class C
            {
                void Default()
                {
                    Memory<byte> retained;
                    using (var owner = MemoryPool<byte>.Shared.Rent(8))
                    {
                        retained = owner.Memory;
                        retained = default(Memory<byte>);
                    }
                    Consume(retained);
                }
                void Array()
                {
                    Memory<byte> retained;
                    using (var owner = MemoryPool<byte>.Shared.Rent(8))
                    {
                        retained = owner.Memory;
                        retained = new byte[1];
                    }
                    Consume(retained);
                }
                void Object()
                {
                    Memory<byte> retained;
                    using (var owner = MemoryPool<byte>.Shared.Rent(8))
                    {
                        retained = owner.Memory;
                        retained = new Memory<byte>(new byte[1]);
                    }
                    Consume(retained);
                }
                void Consume(Memory<byte> value) { }
            }
            """);
    }
}
