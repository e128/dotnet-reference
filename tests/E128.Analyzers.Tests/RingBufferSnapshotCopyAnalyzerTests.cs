using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RingBufferSnapshotCopyAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheRingSnapshotLoopCopiesOneElementAtATime()
    {
        return AnalyzerTestRunner.VerifyAsync<RingBufferSnapshotCopyAnalyzer>("""
                           using System;
                           using System.Collections.Generic;
                           using System.Threading;

                           class C
                           {
                               private readonly List<string> _items = new();
                               private int _next;

                               string[] Snapshot(int count, CancellationToken cancellationToken)
                               {
                                   var items = _items;
                                   var size = items.Count;
                                   var take = Math.Clamp(count, 0, size);
                                   var result = new string[take];
                                   var index = _next - 1;

                                   {|E128458:for (var i = 0; i < take; i++)
                                   {
                                       cancellationToken.ThrowIfCancellationRequested();
                                       if (index < 0)
                                       {
                                           index = size - 1;
                                       }

                                       result[i] = items[index];
                                       index--;
                                   }|}

                                   return result;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheTargetArrayIsAssignedAfterItsDeclaration()
    {
        return AnalyzerTestRunner.VerifyAsync<RingBufferSnapshotCopyAnalyzer>("""
                           using System;
                           using System.Collections.Generic;
                           using System.Threading;

                           class C
                           {
                               private readonly List<string> _items = new();
                               private int _next;

                               string[] Snapshot(int count, CancellationToken cancellationToken)
                               {
                                   string[] result;
                                   lock (this)
                                   {
                                       var items = _items;
                                       var size = items.Count;
                                       var take = Math.Clamp(count, 0, size);
                                       result = new string[take];
                                       var index = _next - 1;

                                       {|E128458:for (var i = 0; i < take; i++)
                                       {
                                           cancellationToken.ThrowIfCancellationRequested();
                                           if (index < 0)
                                           {
                                               index = size - 1;
                                           }

                                           result[i] = items[index];
                                           index--;
                                       }|}
                                   }

                                   return result;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLoopHasNoCancellationCheck()
    {
        return AnalyzerTestRunner.VerifyAsync<RingBufferSnapshotCopyAnalyzer>("""
                           using System;
                           using System.Collections.Generic;
                           using System.Threading;

                           class C
                           {
                               private readonly List<string> _items = new();
                               private int _next;

                               string[] Snapshot(int count)
                               {
                                   var items = _items;
                                   var size = items.Count;
                                   var take = Math.Clamp(count, 0, size);
                                   var result = new string[take];
                                   var index = _next - 1;

                                   for (var i = 0; i < take; i++)
                                   {
                                       if (index < 0)
                                       {
                                           index = size - 1;
                                       }

                                       result[i] = items[index];
                                       index--;
                                   }

                                   return result;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSourceIsAnArray()
    {
        return AnalyzerTestRunner.VerifyAsync<RingBufferSnapshotCopyAnalyzer>("""
                           using System;
                           using System.Threading;

                           class C
                           {
                               private readonly string[] _items = new string[4];
                               private int _next;

                               string[] Snapshot(int count, CancellationToken cancellationToken)
                               {
                                   var items = _items;
                                   var size = items.Length;
                                   var take = Math.Clamp(count, 0, size);
                                   var result = new string[take];
                                   var index = _next - 1;

                                   for (var i = 0; i < take; i++)
                                   {
                                       cancellationToken.ThrowIfCancellationRequested();
                                       if (index < 0)
                                       {
                                           index = size - 1;
                                       }

                                       result[i] = items[index];
                                       index--;
                                   }

                                   return result;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBoundIsNotClampedToTheSize()
    {
        return AnalyzerTestRunner.VerifyAsync<RingBufferSnapshotCopyAnalyzer>("""
                           using System;
                           using System.Collections.Generic;
                           using System.Threading;

                           class C
                           {
                               private readonly List<string> _items = new();
                               private int _next;

                               string[] Snapshot(int take, CancellationToken cancellationToken)
                               {
                                   var items = _items;
                                   var size = items.Count;
                                   var result = new string[take];
                                   var index = _next - 1;

                                   for (var i = 0; i < take; i++)
                                   {
                                       cancellationToken.ThrowIfCancellationRequested();
                                       if (index < 0)
                                       {
                                           index = size - 1;
                                       }

                                       result[i] = items[index];
                                       index--;
                                   }

                                   return result;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLoopBodyHasAnotherStatement()
    {
        return AnalyzerTestRunner.VerifyAsync<RingBufferSnapshotCopyAnalyzer>("""
                           using System;
                           using System.Collections.Generic;
                           using System.Threading;

                           class C
                           {
                               private readonly List<string> _items = new();
                               private int _next;

                               string[] Snapshot(int count, CancellationToken cancellationToken)
                               {
                                   var items = _items;
                                   var size = items.Count;
                                   var take = Math.Clamp(count, 0, size);
                                   var result = new string[take];
                                   var index = _next - 1;

                                   for (var i = 0; i < take; i++)
                                   {
                                       cancellationToken.ThrowIfCancellationRequested();
                                       if (index < 0)
                                       {
                                           index = size - 1;
                                       }

                                       result[i] = items[index];
                                       index--;
                                       _ = i;
                                   }

                                   return result;
                               }
                           }
                           """);
    }
}
