using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ConcurrentDictionaryGetOrAddClosureCodeFixTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RewritesSimpleLambdaToStaticOverload()
    {
        return CodeFixTestRunner.RunAsync<ConcurrentDictionaryGetOrAddClosureAnalyzer, ConcurrentDictionaryGetOrAddClosureCodeFixProvider>(
            """
            using System.Collections.Concurrent;

            class Item
            {
                public Item(int value)
                {
                    Value = value;
                }

                public int Value { get; }
            }

            class C
            {
                private readonly ConcurrentDictionary<string, Item> _cache = new();

                Item M(string key, int argument)
                {
                    return {|#0:_cache.GetOrAdd(key, _ => new Item(argument))|};
                }
            }
            """,
            """
            using System.Collections.Concurrent;

            class Item
            {
                public Item(int value)
                {
                    Value = value;
                }

                public int Value { get; }
            }

            class C
            {
                private readonly ConcurrentDictionary<string, Item> _cache = new();

                Item M(string key, int argument)
                {
                    return _cache.GetOrAdd(key, static (_, arg) => new Item(arg), argument);
                }
            }
            """,
            expected: [new DiagnosticResult("E128408", DiagnosticSeverity.Warning).WithLocation(0)],
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RewritesParenthesizedLambdaAndChoosesUniqueStateName()
    {
        return CodeFixTestRunner.RunAsync<ConcurrentDictionaryGetOrAddClosureAnalyzer, ConcurrentDictionaryGetOrAddClosureCodeFixProvider>(
            """
            using System.Collections.Concurrent;

            class Item
            {
                public Item(int value)
                {
                    Value = value;
                }

                public int Value { get; }
            }

            class C
            {
                private readonly ConcurrentDictionary<string, Item> _cache = new();

                Item M(string key, int arg)
                {
                    return {|#0:_cache.GetOrAdd(key, (k) => new Item(arg))|};
                }
            }
            """,
            """
            using System.Collections.Concurrent;

            class Item
            {
                public Item(int value)
                {
                    Value = value;
                }

                public int Value { get; }
            }

            class C
            {
                private readonly ConcurrentDictionary<string, Item> _cache = new();

                Item M(string key, int arg)
                {
                    return _cache.GetOrAdd(key, static (k, arg1) => new Item(arg1), arg);
                }
            }
            """,
            expected: [new DiagnosticResult("E128408", DiagnosticSeverity.Warning).WithLocation(0)],
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RewritesBlockLambda()
    {
        return CodeFixTestRunner.RunAsync<ConcurrentDictionaryGetOrAddClosureAnalyzer, ConcurrentDictionaryGetOrAddClosureCodeFixProvider>(
            """
            using System.Collections.Concurrent;

            class Item
            {
                public Item(int value)
                {
                    Value = value;
                }

                public int Value { get; }
            }

            class C
            {
                private readonly ConcurrentDictionary<string, Item> _cache = new();

                Item M(string key, int argument)
                {
                    return {|#0:_cache.GetOrAdd(key, k =>
                    {
                        _ = k;
                        return new Item(argument);
                    })|};
                }
            }
            """,
            """
            using System.Collections.Concurrent;

            class Item
            {
                public Item(int value)
                {
                    Value = value;
                }

                public int Value { get; }
            }

            class C
            {
                private readonly ConcurrentDictionary<string, Item> _cache = new();

                Item M(string key, int argument)
                {
                    return _cache.GetOrAdd(key, static (k, arg) =>
                    {
                        _ = k;
                        return new Item(arg);
                    }, argument);
                }
            }
            """,
            expected: [new DiagnosticResult("E128408", DiagnosticSeverity.Warning).WithLocation(0)],
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenFactoryCapturesMultipleSymbols()
    {
        return CodeFixTestRunner.NoFixAsync<ConcurrentDictionaryGetOrAddClosureAnalyzer, ConcurrentDictionaryGetOrAddClosureCodeFixProvider>(
            """
            using System.Collections.Concurrent;

            class Item
            {
                public Item(int value)
                {
                    Value = value;
                }

                public int Value { get; }
            }

            class C
            {
                private readonly ConcurrentDictionary<string, Item> _cache = new();

                Item M(string key, int first, int second)
                {
                    return {|E128408:_cache.GetOrAdd(key, _ => new Item(first + second))|};
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }
}
