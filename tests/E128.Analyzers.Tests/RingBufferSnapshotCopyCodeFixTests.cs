using System.Text;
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

                if (take > 0 && !cancellationToken.CanBeCanceled && items is not null && size == items.Count && take <= size && index < size && result is not null && result.Length == take)
                {
                    var start = (index < 0 ? size : index + 1) - take;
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
                else
                {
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

                if (take > 0 && !cancellationToken.CanBeCanceled && items is not null && size == items.Count && take <= size && index < size && result is not null && result.Length == take)
                {
                    var start2 = (index < 0 ? size : index + 1) - take;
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
                else
                {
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
                }

                _ = start;
                return result;
            }
        }
        """;

    private const string OuterParameterSource =
        """
        using System;
        using System.Collections.Generic;
        using System.Threading;

        class C
        {
            private readonly List<string> _items = new();
            private int _next = 0;

            string[] Snapshot(int count, int first, CancellationToken cancellationToken)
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

    private const string OuterParameterFixed =
        """
        using System;
        using System.Collections.Generic;
        using System.Threading;

        class C
        {
            private readonly List<string> _items = new();
            private int _next = 0;

            string[] Snapshot(int count, int first, CancellationToken cancellationToken)
            {
                var items = _items;
                var size = items.Count;
                var take = Math.Clamp(count, 0, size);
                var result = new string[take];
                var index = _next - 1;

                if (take > 0 && !cancellationToken.CanBeCanceled && items is not null && size == items.Count && take <= size && index < size && result is not null && result.Length == take)
                {
                    var start = (index < 0 ? size : index + 1) - take;
                    if (start >= 0)
                    {
                        items.CopyTo(start, result, 0, take);
                    }
                    else
                    {
                        start += size;
                        var first2 = size - start;
                        items.CopyTo(start, result, 0, first2);
                        items.CopyTo(0, result, first2, take - first2);
                    }
                    Array.Reverse(result);
                }
                else
                {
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
                }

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
    public Task CodeFix_AvoidsAParameterOutsideTheLoopBlock()
    {
        return CodeFixTestRunner.RunAsync<RingBufferSnapshotCopyAnalyzer, RingBufferSnapshotCopyCodeFixProvider>(
            OuterParameterSource,
            OuterParameterFixed,
            options: CodeFixTestRunner.StrictWarnings);
    }

    private static string Edit(string source, params (string Old, string New)[] edits)
    {
        var builder = new StringBuilder(source);
        foreach (var (oldText, newText) in edits)
        {
            builder.Replace(oldText, newText);
        }

        return builder.ToString();
    }

    private static string WithFieldToken(string basic, string field)
    {
        return Edit(
            basic,
            ("int count, CancellationToken cancellationToken", "int count"),
            ("cancellationToken", "_token"),
            ("private int _next = 0;", "private int _next = 0;\n    " + field));
    }

    private static string WithPreamble(string preamble)
    {
        return Edit(BasicSource, ("var items = _items;", preamble + "\n        var items = _items;"));
    }

    private static Task NoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<RingBufferSnapshotCopyAnalyzer, RingBufferSnapshotCopyCodeFixProvider>(source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_GuardsTheBulkCopyOnAReadonlyFieldToken()
    {
        const string field = "private readonly CancellationToken _token = default;";
        return CodeFixTestRunner.RunAsync<RingBufferSnapshotCopyAnalyzer, RingBufferSnapshotCopyCodeFixProvider>(
            WithFieldToken(BasicSource, field),
            WithFieldToken(BasicFixed, field),
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_GuardsTheBulkCopyOnAnUnwrittenLocalToken()
    {
        const string declaration = "var token = cancellationToken;\n        var items = _items;";
        return CodeFixTestRunner.RunAsync<RingBufferSnapshotCopyAnalyzer, RingBufferSnapshotCopyCodeFixProvider>(
            Edit(
                BasicSource,
                ("var items = _items;", declaration),
                ("cancellationToken.ThrowIf", "token.ThrowIf")),
            Edit(
                BasicFixed,
                ("var items = _items;", declaration),
                ("cancellationToken.ThrowIf", "token.ThrowIf"),
                ("!cancellationToken.CanBeCanceled", "!token.CanBeCanceled")),
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_KeepsAnEscapedTokenName()
    {
        return CodeFixTestRunner.RunAsync<RingBufferSnapshotCopyAnalyzer, RingBufferSnapshotCopyCodeFixProvider>(
            Edit(BasicSource, ("cancellationToken", "@params")),
            Edit(BasicFixed, ("cancellationToken", "@params")),
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_QualifiesArray_WhenATypeNamedArrayIsInScope()
    {
        var shadow = ("private int _next = 0;", "private int _next = 0;\n\n    private sealed class Array\n    {\n    }");
        return CodeFixTestRunner.RunAsync<RingBufferSnapshotCopyAnalyzer, RingBufferSnapshotCopyCodeFixProvider>(
            Edit(BasicSource, shadow),
            Edit(BasicFixed, shadow, ("Array.Reverse(result);", "global::System.Array.Reverse(result);")),
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheTokenIsAProperty()
    {
        return NoFixAsync(WithFieldToken(BasicSource, "private CancellationToken _token => default;"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheTokenIsAMutableField()
    {
        return NoFixAsync(WithFieldToken(BasicSource, "private CancellationToken _token = default;"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheTokenIsReadFromAMember()
    {
        return NoFixAsync(
            Edit(
                BasicSource,
                ("CancellationToken cancellationToken", "CancellationTokenSource source"),
                ("cancellationToken.ThrowIf", "source.Token.ThrowIf")));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheTokenIsReassignedBeforeTheLoop()
    {
        return NoFixAsync(WithPreamble("cancellationToken = default;"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenALambdaCanWriteTheToken()
    {
        return NoFixAsync(WithPreamble("Action reset = () => cancellationToken = default;\n        reset();"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheTokenIsPassedByReference()
    {
        return NoFixAsync(
            Edit(
                WithPreamble("Reset(ref cancellationToken);"),
                ("string[] Snapshot", "static void Reset(ref CancellationToken token) { }\n\n    string[] Snapshot")));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheIndexIsReadAfterTheLoop()
    {
        return NoFixAsync(Edit(BasicSource, ("return result;", "_ = index;\n        return result;")));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheIndexIsCapturedByALocalFunction()
    {
        return NoFixAsync(
            Edit(BasicSource, ("return result;", "int Next() => index;\n        _ = Next();\n        return result;")));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheLoopCounterIsNotAnInt()
    {
        return NoFixAsync(Edit(BasicSource, ("for (var i = 0;", "for (byte i = 0;")));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheTargetArrayIsCovariant()
    {
        return NoFixAsync(
            Edit(
                BasicSource,
                ("List<string>", "List<object>"),
                ("string[] Snapshot", "object[] Snapshot"),
                ("var result = new string[take];", "object[] result = new string[take];")));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheLoopContainsADirective()
    {
        return NoFixAsync(DirectiveSource);
    }
}
