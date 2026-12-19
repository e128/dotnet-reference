using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ConcurrentDictionaryGetOrAddClosureFixExtraBranchTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_EscapesKeywordCaptureUsedTwice()
    {
        return CodeFixTestRunner.RunAsync<ConcurrentDictionaryGetOrAddClosureAnalyzer, ConcurrentDictionaryGetOrAddClosureCodeFixProvider>(
            """
            using System.Collections.Concurrent;

            class C
            {
                int Get(ConcurrentDictionary<int, int> cache, int key, int @class)
                    => {|E128408:cache.GetOrAdd(key, k => k + @class + @class)|};
            }
            """,
            """
            using System.Collections.Concurrent;

            class C
            {
                int Get(ConcurrentDictionary<int, int> cache, int key, int @class)
                    => cache.GetOrAdd(key, static (k, arg) => k + arg + arg, @class);
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenLambdaParameterHasAnAttribute()
    {
        return CodeFixTestRunner.NoFixAsync<ConcurrentDictionaryGetOrAddClosureAnalyzer, ConcurrentDictionaryGetOrAddClosureCodeFixProvider>(
            """
            using System.Collections.Concurrent;
            using System.Runtime.InteropServices;

            class C
            {
                int Get(ConcurrentDictionary<int, int> cache, int key, int value)
                    => {|E128408:cache.GetOrAdd(key, ([In] int k) => k + value)|};
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }
}
