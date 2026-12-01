using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RetainedMemoryAfterDisposeAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheMemoryIsReadAfterTheUsing()
    {
        return AnalyzerTestRunner.VerifyAsync<RetainedMemoryAfterDisposeAnalyzer>("""
                           using System;
                           using System.Buffers;

                           class C
                           {
                               void Run()
                               {
                                   Memory<byte> retained;
                                   using (var owner = MemoryPool<byte>.Shared.Rent(1))
                                   {
                                       retained = owner.Memory;
                                   }

                                   Consume([|retained|]);
                               }

                               void Consume(Memory<byte> memory) { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheSliceIsReadAfterTheUsing()
    {
        return AnalyzerTestRunner.VerifyAsync<RetainedMemoryAfterDisposeAnalyzer>("""
                           using System;
                           using System.Buffers;

                           class C
                           {
                               void Run()
                               {
                                   Memory<byte> retained;
                                   using (var owner = MemoryPool<byte>.Shared.Rent(2))
                                   {
                                       retained = owner.Memory.Slice(0, 1);
                                   }

                                   Consume([|retained|]);
                               }

                               void Consume(Memory<byte> memory) { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReadIsInsideTheUsing()
    {
        return AnalyzerTestRunner.VerifyAsync<RetainedMemoryAfterDisposeAnalyzer>("""
                           using System;
                           using System.Buffers;

                           class C
                           {
                               void Run()
                               {
                                   using (var owner = MemoryPool<byte>.Shared.Rent(1))
                                   {
                                       var retained = owner.Memory;
                                       Consume(retained);
                                   }
                               }

                               void Consume(Memory<byte> memory) { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheOwnerIsNotAMemoryOwner()
    {
        return AnalyzerTestRunner.VerifyAsync<RetainedMemoryAfterDisposeAnalyzer>("""
                           using System;

                           class C
                           {
                               void Run()
                               {
                                   Memory<byte> retained;
                                   using (var disposable = new Disposable())
                                   {
                                       retained = default;
                                   }

                                   Consume(retained);
                               }

                               void Consume(Memory<byte> memory) { }
                           }

                           sealed class Disposable : IDisposable
                           {
                               public void Dispose() { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheOwnerDerivesFromMemoryManager()
    {
        return AnalyzerTestRunner.VerifyAsync<RetainedMemoryAfterDisposeAnalyzer>("""
                           using System;
                           using System.Buffers;

                           abstract class Owner : MemoryManager<byte>
                           {
                               public override Span<byte> GetSpan() => default;
                               public override MemoryHandle Pin(int elementIndex = 0) => default;
                               public override void Unpin() { }
                               protected override void Dispose(bool disposing) { }
                           }

                           class C
                           {
                               void Run(Owner owner)
                               {
                                   Memory<byte> retained;
                                   using (owner)
                                   {
                                       retained = owner.Memory;
                                   }

                                   Consume([|retained|]);
                               }

                               void Consume(Memory<byte> memory) { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheRetainedLocalIsReassignedAfterTheUsing()
    {
        return AnalyzerTestRunner.VerifyAsync<RetainedMemoryAfterDisposeAnalyzer>("""
                           using System;
                           using System.Buffers;

                           class C
                           {
                               void Run()
                               {
                                   Memory<byte> retained;
                                   using (var owner = MemoryPool<byte>.Shared.Rent(1))
                                   {
                                       retained = owner.Memory;
                                   }

                                   retained = default;
                                   Consume(retained);
                               }

                               void Consume(Memory<byte> memory) { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenOneLaterWriteFollowsTwoOwnerAssignments()
    {
        return AnalyzerTestRunner.VerifyAsync<RetainedMemoryAfterDisposeAnalyzer>("""
                           using System;
                           using System.Buffers;

                           class C
                           {
                               void Run(bool flag)
                               {
                                   Memory<byte> retained;
                                   using (var owner = MemoryPool<byte>.Shared.Rent(8))
                                   {
                                       retained = owner.Memory;
                                       if (flag)
                                       {
                                           retained = owner.Memory.Slice(2);
                                       }
                                   }

                                   retained = new byte[4];
                                   Consume(retained);
                               }

                               void Consume(Memory<byte> memory) { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsCopiedInsideTheUsing()
    {
        return AnalyzerTestRunner.VerifyAsync<RetainedMemoryAfterDisposeAnalyzer>("""
                           using System;
                           using System.Buffers;

                           class C
                           {
                               void Run()
                               {
                                   Memory<byte> retained;
                                   using (var owner = MemoryPool<byte>.Shared.Rent(8))
                                   {
                                       retained = owner.Memory;
                                       retained = retained.ToArray();
                                   }

                                   Consume(retained);
                               }

                               void Consume(Memory<byte> memory) { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenOnlyAConditionalWriteInsideTheUsingFollowsTheOwnerAssignment()
    {
        return AnalyzerTestRunner.VerifyAsync<RetainedMemoryAfterDisposeAnalyzer>("""
                           using System;
                           using System.Buffers;

                           class C
                           {
                               void Run(bool flag)
                               {
                                   Memory<byte> retained;
                                   using (var owner = MemoryPool<byte>.Shared.Rent(8))
                                   {
                                       retained = owner.Memory;
                                       if (flag)
                                       {
                                           retained = default;
                                       }
                                   }

                                   Consume([|retained|]);
                               }

                               void Consume(Memory<byte> memory) { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsFilledByAnOutArgumentAfterTheUsing()
    {
        return AnalyzerTestRunner.VerifyAsync<RetainedMemoryAfterDisposeAnalyzer>("""
                           using System;
                           using System.Buffers;

                           class C
                           {
                               void Run()
                               {
                                   Memory<byte> retained;
                                   using (var owner = MemoryPool<byte>.Shared.Rent(8))
                                   {
                                       retained = owner.Memory;
                                   }

                                   Fill(out retained);
                                   Consume(retained);
                               }

                               void Fill(out Memory<byte> memory) { memory = default; }

                               void Consume(Memory<byte> memory) { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalIsDeconstructedAfterTheUsing()
    {
        return AnalyzerTestRunner.VerifyAsync<RetainedMemoryAfterDisposeAnalyzer>("""
                           using System;
                           using System.Buffers;

                           class C
                           {
                               void Run()
                               {
                                   Memory<byte> retained;
                                   int count;
                                   using (var owner = MemoryPool<byte>.Shared.Rent(8))
                                   {
                                       retained = owner.Memory;
                                   }

                                   (retained, count) = Get();
                                   Consume(retained);
                               }

                               (Memory<byte>, int) Get() => default;

                               void Consume(Memory<byte> memory) { }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheLocalIsReassignedFromAnotherAliasOfTheOwner()
    {
        return AnalyzerTestRunner.VerifyAsync<RetainedMemoryAfterDisposeAnalyzer>("""
                           using System;
                           using System.Buffers;

                           class C
                           {
                               void Run()
                               {
                                   Memory<byte> retained;
                                   using (var owner = MemoryPool<byte>.Shared.Rent(8))
                                   {
                                       retained = owner.Memory;
                                       var alias = owner.Memory.Slice(1);
                                       retained = alias;
                                   }

                                   Consume([|retained|]);
                               }

                               void Consume(Memory<byte> memory) { }
                           }
                           """);
    }
}
