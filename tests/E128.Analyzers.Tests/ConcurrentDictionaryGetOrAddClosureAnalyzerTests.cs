using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ConcurrentDictionaryGetOrAddClosureAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFactoryCapturesParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryGetOrAddClosureAnalyzer>("""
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
                    return {|E128408:_cache.GetOrAdd(key, _ => new Item(argument))|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenBlockFactoryCapturesLocal()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryGetOrAddClosureAnalyzer>("""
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
                    return {|E128408:_cache.GetOrAdd(key, k => { _ = k; return new Item(argument); })|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenFactoryIsStatic()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryGetOrAddClosureAnalyzer>("""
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

                Item M(string key)
                {
                    return _cache.GetOrAdd(key, static _ => new Item(1));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenFactoryCapturesOnlyField()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryGetOrAddClosureAnalyzer>("""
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
                private readonly Item _shared = new(1);

                Item M(string key)
                {
                    return _cache.GetOrAdd(key, _ => _shared);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenValueOverloadIsUsed()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryGetOrAddClosureAnalyzer>("""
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

                Item M(string key)
                {
                    return _cache.GetOrAdd(key, new Item(1));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenOnlyNameOfCapturedArgumentIsUsed()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryGetOrAddClosureAnalyzer>("""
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
                    return _cache.GetOrAdd(key, _ => new Item(nameof(argument).Length));
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCollectionIsNotConcurrentDictionary()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryGetOrAddClosureAnalyzer>("""
            using System;

            class FakeCache
            {
                public TValue GetOrAdd<TKey, TValue>(TKey key, Func<TKey, TValue> factory) => factory(key);
            }

            class C
            {
                private readonly FakeCache _cache = new();

                int M(string key, int argument)
                {
                    return _cache.GetOrAdd(key, _ => argument);
                }
            }
            """);
    }
}
