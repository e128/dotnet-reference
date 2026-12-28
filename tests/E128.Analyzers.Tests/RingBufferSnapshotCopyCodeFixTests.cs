using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RingBufferSnapshotCopyCodeFixTests
{
    private const string BasicSource =
        """
        using System;
        using System.Collections.Generic;
        using System.Threading;

        class C
        {
            private readonly List<string> _items = new();
            private int _next = 0;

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
        """;

    private const string BasicFixed =
        """
        using System;
        using System.Collections.Generic;
        using System.Threading;

        class C
        {
            private readonly List<string> _items = new();
            private int _next = 0;

            string[] Snapshot(int count, CancellationToken cancellationToken)
            {
                var items = _items;
                var size = items.Count;
                var take = Math.Clamp(count, 0, size);
                var result = new string[take];
                var index = _next - 1;

                if (take > 0)
                {
                    var start = _next - take;
                    if (start >= 0)
                    {
                        items.CopyTo(start, result, 0, take);
                    }
                    else
                    {
                        start += size;
                        var first = size - start;
                        items.CopyTo(start, result, 0, first);
                        items.CopyTo(0, result, first, take - first);
                    }
                    Array.Reverse(result);
                }

                return result;
            }
        }
        """;

    private const string UniqueNameSource =
        """
        using System;
        using System.Collections.Generic;
        using System.Threading;

        class C
        {
            private readonly List<string> _items = new();
            private int _next = 0;

            string[] Snapshot(int count, CancellationToken cancellationToken)
            {
                var start = 0;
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

                _ = start;
                return result;
            }
        }
        """;

    private const string UniqueNameFixed =
        """
        using System;
        using System.Collections.Generic;
        using System.Threading;

        class C
        {
            private readonly List<string> _items = new();
            private int _next = 0;

            string[] Snapshot(int count, CancellationToken cancellationToken)
            {
                var start = 0;
                var items = _items;
                var size = items.Count;
                var take = Math.Clamp(count, 0, size);
                var result = new string[take];
                var index = _next - 1;

                if (take > 0)
                {
                    var start2 = _next - take;
                    if (start2 >= 0)
                    {
                        items.CopyTo(start2, result, 0, take);
                    }
                    else
                    {
                        start2 += size;
                        var first = size - start2;
                        items.CopyTo(start2, result, 0, first);
                        items.CopyTo(0, result, first, take - first);
                    }
                    Array.Reverse(result);
                }

                _ = start;
                return result;
            }
        }
        """;

    private const string DirectiveSource =
        """
        using System;
        using System.Collections.Generic;
        using System.Threading;

        class C
        {
            private readonly List<string> _items = new();
            private int _next = 0;

            string[] Snapshot(int count, CancellationToken cancellationToken)
            {
                var items = _items;
                var size = items.Count;
                var take = Math.Clamp(count, 0, size);
                var result = new string[take];
                var index = _next - 1;

                {|E128458:for (var i = 0; i < take; i++)
                {
        #pragma warning disable CS0219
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
        """;

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesTheRingLoopWithCopyToAndReverse()
    {
        return CodeFixTestRunner.RunAsync<RingBufferSnapshotCopyAnalyzer, RingBufferSnapshotCopyCodeFixProvider>(
            BasicSource,
            BasicFixed,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_UsesAUniqueStartLocalName()
    {
        return CodeFixTestRunner.RunAsync<RingBufferSnapshotCopyAnalyzer, RingBufferSnapshotCopyCodeFixProvider>(
            UniqueNameSource,
            UniqueNameFixed,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheLoopContainsADirective()
    {
        return CodeFixTestRunner.NoFixAsync<RingBufferSnapshotCopyAnalyzer, RingBufferSnapshotCopyCodeFixProvider>(
            DirectiveSource);
    }
}
