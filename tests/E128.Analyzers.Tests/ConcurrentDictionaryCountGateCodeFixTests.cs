using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ConcurrentDictionaryCountGateCodeFixTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_DeclinesAParenthesizedGate()
    {
        return CodeFixTestRunner.NoFixAsync<ConcurrentDictionaryCountGateAnalyzer, ConcurrentDictionaryCountGateCodeFixProvider>("""
            using System.Collections.Concurrent;
            class C
            {
                bool M(ConcurrentDictionary<string, int> map, string key)
                {
                    return {|E128430:((map.Count > 0))|} && map.TryGetValue(key, out _);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_DropsTheCountGate()
    {
        return CodeFixTestRunner.RunAsync<ConcurrentDictionaryCountGateAnalyzer, ConcurrentDictionaryCountGateCodeFixProvider>(
            """
            using System.Collections.Concurrent;
            class C
            {
                bool M(ConcurrentDictionary<string, int> map, string key)
                {
                    return {|E128430:map.Count > 0|} && map.TryGetValue(key, out _);
                }
            }
            """,
            """
            using System.Collections.Concurrent;
            class C
            {
                bool M(ConcurrentDictionary<string, int> map, string key)
                {
                    return map.TryGetValue(key, out _);
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_DropsTheIsEmptyGateAndKeepsOtherOperands()
    {
        return CodeFixTestRunner.RunAsync<ConcurrentDictionaryCountGateAnalyzer, ConcurrentDictionaryCountGateCodeFixProvider>(
            """
            using System.Collections.Concurrent;
            class C
            {
                bool M(ConcurrentDictionary<string, int> map, string key, bool flag)
                {
                    return {|E128430:!map.IsEmpty|} && flag && map.TryGetValue(key, out _);
                }
            }
            """,
            """
            using System.Collections.Concurrent;
            class C
            {
                bool M(ConcurrentDictionary<string, int> map, string key, bool flag)
                {
                    return flag && map.TryGetValue(key, out _);
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }
}
