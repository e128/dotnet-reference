using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ConcurrentDictionaryDoubleLookupAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task ContainsKey_ThenIndexer_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryDoubleLookupAnalyzer>("""
            using System.Collections.Concurrent;
            class C
            {
                int M(ConcurrentDictionary<string, int> map, string key)
                {
                    if ({|E128208:map.ContainsKey(key)|})
                    {
                        return map[key];
                    }

                    return 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ContainsKey_OutsideIf_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryDoubleLookupAnalyzer>("""
            using System.Collections.Concurrent;
            class C
            {
                bool M(ConcurrentDictionary<string, int> map, string key)
                {
                    return map.ContainsKey(key);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Dictionary_NotConcurrent_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryDoubleLookupAnalyzer>("""
            using System.Collections.Generic;
            class C
            {
                int M(Dictionary<string, int> map, string key)
                {
                    if (map.ContainsKey(key))
                    {
                        return map[key];
                    }

                    return 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task DifferentKey_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryDoubleLookupAnalyzer>("""
            using System.Collections.Concurrent;
            class C
            {
                int M(ConcurrentDictionary<string, int> map, string key, string other)
                {
                    if (map.ContainsKey(key))
                    {
                        return map[other];
                    }

                    return 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task IndexerWrite_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryDoubleLookupAnalyzer>("""
            using System.Collections.Concurrent;
            class C
            {
                void M(ConcurrentDictionary<string, int> map, string key)
                {
                    if (map.ContainsKey(key))
                    {
                        map[key] = 1;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task LiteralKey_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryDoubleLookupAnalyzer>("""
            using System.Collections.Concurrent;
            class C
            {
                int M(ConcurrentDictionary<string, int> map)
                {
                    if ({|E128208:map.ContainsKey("key")|})
                    {
                        return map["key"];
                    }

                    return 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ParenthesizedCondition_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryDoubleLookupAnalyzer>("""
            using System.Collections.Concurrent;
            class C
            {
                int M(ConcurrentDictionary<string, int> map, string key)
                {
                    if (({|E128208:map.ContainsKey(key)|}))
                    {
                        return map[key];
                    }

                    return 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ContainsKey_ThenMemberWriteThroughIndexer_Fires()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryDoubleLookupAnalyzer>("""
            using System.Collections.Concurrent;
            class Box { public int Value; }
            class C
            {
                void M(ConcurrentDictionary<string, Box> map, string key)
                {
                    if ({|E128208:map.ContainsKey(key)|})
                    {
                        map[key].Value = 1;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SameMemberOnDifferentReceivers_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryDoubleLookupAnalyzer>("""
            using System.Collections.Concurrent;
            class Item
            {
                public string Id = "";
            }

            class C
            {
                int M(ConcurrentDictionary<string, int> map, Item first, Item second)
                {
                    if (map.ContainsKey(first.Id))
                    {
                        return map[second.Id];
                    }

                    return 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TryRemoveInBody_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryDoubleLookupAnalyzer>("""
            using System.Collections.Concurrent;
            class C
            {
                int M(ConcurrentDictionary<string, int> map, string key)
                {
                    if (map.ContainsKey(key))
                    {
                        var before = map[key];
                        map.TryRemove(key, out _);
                        return before + map[key];
                    }

                    return 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TryUpdateInBody_Silent()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryDoubleLookupAnalyzer>("""
            using System.Collections.Concurrent;
            class C
            {
                int M(ConcurrentDictionary<string, int> map, string key)
                {
                    if (map.ContainsKey(key))
                    {
                        var before = map[key];
                        map.TryUpdate(key, 1, before);
                        return before + map[key];
                    }

                    return 0;
                }
            }
            """);
    }
}
