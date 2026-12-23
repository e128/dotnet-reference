using System.Threading.Tasks;
using E128.Analyzers.Design;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

/// <summary>
///     Runs Fix All over two diagnostics in one document for fixers that add a using directive,
///     a member, or a sibling node. The batch fixer merges the text changes of each fix, so two
///     fixes that add the same using or a member at the same place can conflict. One diagnostic
///     per document never exercises that merge. The IndexOfAny, SearchValues, and alternate lookup
///     fixers offer no Fix All, so their cases check that one fix at a time converges.
/// </summary>
public sealed class FixAllMultipleDiagnosticsTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task AsyncDisposableWithoutDisposable_AddsTheUsingOnceForTwoTypes()
    {
        return CodeFixTestRunner.RunAsync<AsyncDisposableWithoutDisposableAnalyzer, AsyncDisposableWithoutDisposableCodeFixProvider>(
            """
            using System.Threading.Tasks;

            class {|E128044:A|} : System.IAsyncDisposable
            {
                public ValueTask DisposeAsync() => ValueTask.CompletedTask;
            }

            class {|E128044:B|} : System.IAsyncDisposable
            {
                public ValueTask DisposeAsync() => ValueTask.CompletedTask;
            }
            """,
            """
            using System;
            using System.Threading.Tasks;

            class A : System.IAsyncDisposable, IDisposable
            {
                public ValueTask DisposeAsync() => ValueTask.CompletedTask;

                public void Dispose()
                {
                }
            }

            class B : System.IAsyncDisposable, IDisposable
            {
                public ValueTask DisposeAsync() => ValueTask.CompletedTask;

                public void Dispose()
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StaticReadonlyFrozenCollection_AddsTheUsingOnceForTwoFields()
    {
        return CodeFixTestRunner.RunAsync<StaticReadonlyFrozenCollectionAnalyzer, StaticReadonlyFrozenCollectionCodeFixProvider>(
            """
            using System.Collections.Generic;
            class C
            {
                private static readonly {|E128027:HashSet<string> Tags = new() { "a", "b" }|};
                private static readonly {|E128027:HashSet<string> Names = new() { "c", "d" }|};
            }
            """,
            """
            using System.Collections.Frozen;
            using System.Collections.Generic;
            class C
            {
                private static readonly FrozenSet<string> Tags = new HashSet<string>() { "a", "b" }.ToFrozenSet();
                private static readonly FrozenSet<string> Names = new HashSet<string>() { "c", "d" }.ToFrozenSet();
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task IndexOfAnyToSearchValues_AddsOneFieldPerReceiver()
    {
        return CodeFixTestRunner.RunAsync<IndexOfAnyToSearchValuesAnalyzer, IndexOfAnyToSearchValuesCodeFixProvider>(
            """
            class C
            {
                void M(string path, string name)
                {
                    var i = {|E128102:path.IndexOfAny(new[] { '/', '\\' })|};
                    var j = {|E128102:name.IndexOfAny(new[] { '.', '-' })|};
                }
            }
            """,
            """
            using System;

            class C
            {
                private static readonly System.Buffers.SearchValues<char> _nameChars = System.Buffers.SearchValues.Create(".-");

                private static readonly System.Buffers.SearchValues<char> _pathChars = System.Buffers.SearchValues.Create("/\\");

                void M(string path, string name)
                {
                    var i = path.AsSpan().IndexOfAny(_pathChars);
                    var j = name.AsSpan().IndexOfAny(_nameChars);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SearchValuesHoisting_HoistsOneFieldPerMethod()
    {
        return CodeFixTestRunner.RunAsync<SearchValuesHoistingAnalyzer, SearchValuesHoistingCodeFixProvider>(
            """
            using System;
            using System.Buffers;

            class C
            {
                bool M(ReadOnlySpan<char> text)
                {
                    return text.ContainsAny({|E128124:SearchValues.Create("abc")|});
                }

                bool N(ReadOnlySpan<char> text)
                {
                    return text.ContainsAny({|E128124:SearchValues.Create("xyz")|});
                }
            }
            """,
            """
            using System;
            using System.Buffers;

            class C
            {
                private static readonly System.Buffers.SearchValues<char> _mSearchValues = SearchValues.Create("abc");
                private static readonly System.Buffers.SearchValues<char> _nSearchValues = SearchValues.Create("xyz");

                bool M(ReadOnlySpan<char> text)
                {
                    return text.ContainsAny(_mSearchValues);
                }

                bool N(ReadOnlySpan<char> text)
                {
                    return text.ContainsAny(_nSearchValues);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AlternateLookup_RewritesTwoLookupsInOneMethod()
    {
        return CodeFixTestRunner.RunAsync<AlternateLookupAnalyzer, AlternateLookupCodeFixProvider>(
            """
            using System;
            using System.Collections.Generic;

            class C
            {
                private readonly Dictionary<string, int> _cache = new();
                private readonly HashSet<string> _names = new();

                int Lookup(ReadOnlySpan<char> key)
                {
                    return _names.Contains({|E128133:new string(key)|}) ? _cache[{|E128133:new string(key)|}] : 0;
                }
            }
            """,
            """
            using System;
            using System.Collections.Generic;

            class C
            {
                private readonly Dictionary<string, int> _cache = new();
                private readonly HashSet<string> _names = new();

                int Lookup(ReadOnlySpan<char> key)
                {
                    return _names.GetAlternateLookup<ReadOnlySpan<char>>().Contains(key) ? _cache.GetAlternateLookup<ReadOnlySpan<char>>()[key] : 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task MutableStaticReadonlyArray_AddsTheUsingOnceForTwoFields()
    {
        return CodeFixTestRunner.RunAsync<MutableStaticReadonlyArrayAnalyzer, MutableStaticReadonlyArrayCodeFixProvider>(
            """
            using System;
            class C
            {
                private static readonly {|E128061:string[] Names = ["a", "b"]|};
                private static readonly {|E128061:int[] Sizes = [1, 2]|};
            }
            """,
            """
            using System;
            using System.Collections.Immutable;

            class C
            {
                private static readonly ImmutableArray<string> Names = ["a", "b"];
                private static readonly ImmutableArray<int> Sizes = [1, 2];
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StaticNumericIncrement_RewritesTwoIncrementsInOneDocument()
    {
        return CodeFixTestRunner.RunAsync<StaticNumericIncrementAnalyzer, StaticNumericIncrementCodeFixProvider>(
            """
            using System.Threading;

            class C
            {
                private static int _counter;
                private static long _total;
                void M() { _counter{|E128087:++|}; _total{|E128087:--|}; }
            }
            """,
            """
            using System.Threading;

            class C
            {
                private static int _counter;
                private static long _total;
                void M() { _ = Interlocked.Increment(ref _counter); _ = Interlocked.Decrement(ref _total); }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task AsyncVoid_AddsTheUsingOnceForTwoMethods()
    {
        return CodeFixTestRunner.RunAsync<AsyncVoidAnalyzer, AsyncVoidCodeFixProvider>(
            """
            class C
            {
                async void {|E128007:First|}()
                {
                }

                async void {|E128007:Second|}()
                {
                }
            }
            """,
            """
            using System.Threading.Tasks;

            class C
            {
                async Task First()
                {
                }

                async Task Second()
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task StaticNumericIncrement_AddsTheUsingOnceForTwoIncrements()
    {
        return CodeFixTestRunner.RunAsync<StaticNumericIncrementAnalyzer, StaticNumericIncrementCodeFixProvider>(
            """
            class C
            {
                private static int _counter;
                private static long _total;
                void M() { _counter{|E128087:++|}; _total{|E128087:--|}; }
            }
            """,
            """
            using System.Threading;

            class C
            {
                private static int _counter;
                private static long _total;
                void M() { _ = Interlocked.Increment(ref _counter); _ = Interlocked.Decrement(ref _total); }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SealedByDefault_SealsTwoPartialClasses()
    {
        return CodeFixTestRunner.RunAsync<SealedByDefaultAnalyzer, SealedByDefaultCodeFixProvider>(
            """
            public class Base { }
            public partial class {|E128005:A|} : Base { }
            internal partial class {|E128005:B|} : Base { }
            """,
            """
            public class Base { }
            public sealed partial class A : Base { }
            internal sealed partial class B : Base { }
            """,
            behaviors: Microsoft.CodeAnalysis.Testing.CodeFixTestBehaviors.SkipLocalDiagnosticCheck,
            options: new CodeFixTestOptions { FixAllIterations = 1 });
    }
}
