using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ConcurrentDictionaryTryGetValueCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<ConcurrentDictionaryDoubleLookupAnalyzer, ConcurrentDictionaryTryGetValueCodeFixProvider>(source, fixedCode);
    }

    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<ConcurrentDictionaryDoubleLookupAnalyzer, ConcurrentDictionaryTryGetValueCodeFixProvider>(source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SingleRead_BecomesTheOutLocal()
    {
        return VerifyFixAsync(
            """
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
            """,
            """
            using System.Collections.Concurrent;
            class C
            {
                int M(ConcurrentDictionary<string, int> map, string key)
                {
                    if (map.TryGetValue(key, out var mapValue))
                    {
                        return mapValue;
                    }

                    return 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task MultipleReads_AllBecomeTheOutLocal()
    {
        return VerifyFixAsync(
            """
            using System.Collections.Concurrent;
            class C
            {
                int M(ConcurrentDictionary<string, int> map, string key)
                {
                    var total = 0;
                    if ({|E128208:map.ContainsKey(key)|})
                    {
                        total = map[key];
                        total += map[key];
                    }

                    return total;
                }
            }
            """,
            """
            using System.Collections.Concurrent;
            class C
            {
                int M(ConcurrentDictionary<string, int> map, string key)
                {
                    var total = 0;
                    if (map.TryGetValue(key, out var mapValue))
                    {
                        total = mapValue;
                        total += mapValue;
                    }

                    return total;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheTrueBodyWritesTheMapThroughAMethodCall()
    {
        return VerifyNoFixAsync(
            """
            using System.Collections.Concurrent;
            class C
            {
                int M(ConcurrentDictionary<string, int> map, string key)
                {
                    var total = 0;
                    if (map.ContainsKey(key))
                    {
                        total += map[key];
                        map.TryAdd(key, 1);
                    }

                    return total;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheTrueBodyWritesTheMapThroughTheIndexer()
    {
        return VerifyNoFixAsync(
            """
            using System.Collections.Concurrent;
            class C
            {
                int M(ConcurrentDictionary<string, int> map, string key)
                {
                    var total = 0;
                    if (map.ContainsKey(key))
                    {
                        total += map[key];
                        map[key] = 1;
                    }

                    return total;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAReadSitsInsideALambda()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using System.Collections.Concurrent;
            using System.Collections.Generic;
            class C
            {
                void M(ConcurrentDictionary<string, int> map, string key)
                {
                    var callbacks = new List<Func<int>>();
                    if ({|E128208:map.ContainsKey(key)|})
                    {
                        callbacks.Add(() => map[key]);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheOutLocalNameIsTaken()
    {
        return VerifyNoFixAsync(
            """
            using System.Collections.Concurrent;
            class C
            {
                int M(ConcurrentDictionary<string, int> map, string key)
                {
                    if ({|E128208:map.ContainsKey(key)|})
                    {
                        var mapValue = 0;
                        return map[key] + mapValue;
                    }

                    return 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheKeyContainsACall()
    {
        return VerifyNoFixAsync(
            """
            using System.Collections.Concurrent;
            class C
            {
                static string GetKey() => "k";

                int M(ConcurrentDictionary<string, int> map, string key)
                {
                    if ({|E128208:map.ContainsKey(GetKey())|})
                    {
                        return map[GetKey()];
                    }

                    return 0;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task OnlyReadsWithTheSameKeyExpression_BecomeTheOutLocal()
    {
        return VerifyFixAsync(
            """
            using System.Collections.Concurrent;
            class Item
            {
                public string Id = "";
            }

            class C
            {
                int M(ConcurrentDictionary<string, int> map, Item first, Item second)
                {
                    if ({|E128208:map.ContainsKey(first.Id)|})
                    {
                        return map[first.Id] + map[second.Id];
                    }

                    return 0;
                }
            }
            """,
            """
            using System.Collections.Concurrent;
            class Item
            {
                public string Id = "";
            }

            class C
            {
                int M(ConcurrentDictionary<string, int> map, Item first, Item second)
                {
                    if (map.TryGetValue(first.Id, out var mapValue))
                    {
                        return mapValue + map[second.Id];
                    }

                    return 0;
                }
            }
            """);
    }
}
