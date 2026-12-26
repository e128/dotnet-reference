using System;
using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ConcurrentDictionaryCountGateAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_CountGateCombinedWithTryGetValue()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryCountGateAnalyzer>("""
            using System.Collections.Concurrent;
            class C
            {
                bool M(ConcurrentDictionary<string, int> map, string key)
                {
                    return {|E128430:map.Count > 0|} && map.TryGetValue(key, out _);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_IsEmptyGateAndReversedCountGate()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryCountGateAnalyzer>("""
            using System.Collections.Concurrent;
            class C
            {
                bool M(ConcurrentDictionary<string, int> map, string key)
                {
                    return {|E128430:!map.IsEmpty|} && map.TryGetValue(key, out _)
                        || {|E128430:0 != map.Count|} && map.TryGetValue(key, out _);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCountIsReadForReportingOrAnotherMapIsProbed()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryCountGateAnalyzer>("""
            using System.Collections.Concurrent;
            class C
            {
                bool M(ConcurrentDictionary<string, int> map, ConcurrentDictionary<string, int> other, string key)
                {
                    _ = map.Count > 0;
                    return map.Count > 0 || other.TryGetValue(key, out _);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new ConcurrentDictionaryCountGateAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ReversedLessThanCountGate()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryCountGateAnalyzer>("""
            using System.Collections.Concurrent;
            class C
            {
                bool M(ConcurrentDictionary<string, int> map, string key)
                {
                    return {|E128430:0 < map.Count|} && map.TryGetValue(key, out _);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCountGateIsPairedWithContainsKey()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryCountGateAnalyzer>("""
            using System.Collections.Concurrent;
            class C
            {
                bool M(ConcurrentDictionary<string, int> map, string key)
                {
                    return map.Count > 0 && map.ContainsKey(key);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCountGateIsPairedWithAnotherMap()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryCountGateAnalyzer>("""
            using System.Collections.Concurrent;
            class C
            {
                bool M(ConcurrentDictionary<string, int> map, ConcurrentDictionary<string, int> other, string key)
                {
                    return map.Count > 0 && other.TryGetValue(key, out _);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForCountComparisonsAndReceiversThatAreNotTheGate()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryCountGateAnalyzer>("""
            using System.Collections.Concurrent;
            using System.Collections.Generic;
            class C
            {
                bool M(ConcurrentDictionary<string, int> map, List<int> list, string key)
                {
                    _ = map.Count > 1 && map.TryGetValue(key, out _);
                    _ = map.Count == 0 && map.TryGetValue(key, out _);
                    _ = map.IsEmpty && map.TryGetValue(key, out _);
                    _ = list.Count > 0 && map.TryGetValue(key, out _);
                    return GetMap().Count > 0 && map.TryGetValue(key, out _);
                }

                ConcurrentDictionary<string, int> GetMap() => new();
            }
            """);
    }
}
