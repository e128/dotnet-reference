using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RetainedMemoryAfterDisposeBranchCoverageTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForMemoryManagerAndConcreteOwner()
    {
        return AnalyzerTestRunner.VerifyAsync<RetainedMemoryAfterDisposeAnalyzer>("""
            using System;
            using System.Buffers;

            sealed class Owner : IMemoryOwner<byte>
            {
                public Memory<byte> Memory => new byte[4];
                public void Dispose() { }
            }

            class C
            {
                void Manager(MemoryManager<byte> owner)
                {
                    Memory<byte> retained;
                    using (owner)
                    {
                        retained = owner.Memory;
                    }
                    Consume({|E128260:retained|});
                }

                void Concrete()
                {
                    Memory<byte> retained;
                    using (var owner = new Owner())
                    {
                        retained = owner.Memory;
                    }
                    Consume({|E128260:retained|});
                }

                void Consume(Memory<byte> memory) { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheMemoryBelongsToAnotherLiveOwner()
    {
        return AnalyzerTestRunner.VerifyAsync<RetainedMemoryAfterDisposeAnalyzer>("""
            using System;
            using System.Buffers;

            class C
            {
                void Run(IMemoryOwner<byte> disposed, IMemoryOwner<byte> live)
                {
                    Memory<byte> retained;
                    using (disposed)
                    {
                        retained = live.Memory;
                    }
                    Consume(retained);
                    live.Dispose();
                }

                void Consume(Memory<byte> memory) { }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForMultipleOwnersAndAnIndependentSingleStatementAssignment()
    {
        return AnalyzerTestRunner.VerifyAsync<RetainedMemoryAfterDisposeAnalyzer>("""
            using System;
            using System.Buffers;

            class C
            {
                void Run()
                {
                    using (IMemoryOwner<byte> first = MemoryPool<byte>.Shared.Rent(1),
                                               second = MemoryPool<byte>.Shared.Rent(1))
                    {
                        Consume(first.Memory);
                        Consume(second.Memory);
                    }

                    Memory<byte> retained;
                    using (var owner = MemoryPool<byte>.Shared.Rent(1))
                        retained = new byte[1];
                    Consume(retained);
                }

                void Consume(Memory<byte> memory) { }
            }
            """);
    }
}
