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

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenLambdaReadsInstanceField()
    {
        return CodeFixTestRunner.NoFixAsync<ConcurrentDictionaryGetOrAddClosureAnalyzer, ConcurrentDictionaryGetOrAddClosureCodeFixProvider>(
            """
            using System.Collections.Concurrent;

            class C
            {
                private readonly ConcurrentDictionary<int, int> _cache = new();
                private readonly int _seed = 1;

                int Get(int key, int argument)
                    => {|E128408:_cache.GetOrAdd(key, _ => argument + _seed)|};
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenLambdaReadsInstanceProperty()
    {
        return CodeFixTestRunner.NoFixAsync<ConcurrentDictionaryGetOrAddClosureAnalyzer, ConcurrentDictionaryGetOrAddClosureCodeFixProvider>(
            """
            using System.Collections.Concurrent;

            class C
            {
                private readonly ConcurrentDictionary<int, int> _cache = new();

                int Seed => 1;

                int Get(int key, int argument)
                    => {|E128408:_cache.GetOrAdd(key, _ => argument + Seed)|};
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AllowsObjectInitializerInsideLambda()
    {
        return CodeFixTestRunner.RunAsync<ConcurrentDictionaryGetOrAddClosureAnalyzer, ConcurrentDictionaryGetOrAddClosureCodeFixProvider>(
            """
            using System.Collections.Concurrent;

            class Item
            {
                public int Value { get; set; }
            }

            class C
            {
                private readonly ConcurrentDictionary<string, Item> _cache = new();

                Item M(string key, int argument)
                    => {|E128408:_cache.GetOrAdd(key, _ => new Item { Value = argument })|};
            }
            """,
            """
            using System.Collections.Concurrent;

            class Item
            {
                public int Value { get; set; }
            }

            class C
            {
                private readonly ConcurrentDictionary<string, Item> _cache = new();

                Item M(string key, int argument)
                    => _cache.GetOrAdd(key, static (_, arg) => new Item { Value = arg }, argument);
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenLambdaUsesThis()
    {
        return CodeFixTestRunner.NoFixAsync<ConcurrentDictionaryGetOrAddClosureAnalyzer, ConcurrentDictionaryGetOrAddClosureCodeFixProvider>(
            """
            using System.Collections.Concurrent;

            class C
            {
                private readonly ConcurrentDictionary<int, int> _cache = new();
                private readonly int _seed = 1;

                int Get(int key, int argument)
                    => {|E128408:_cache.GetOrAdd(key, _ => argument + this._seed)|};
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenLambdaCallsInstanceMethod()
    {
        return CodeFixTestRunner.NoFixAsync<ConcurrentDictionaryGetOrAddClosureAnalyzer, ConcurrentDictionaryGetOrAddClosureCodeFixProvider>(
            """
            using System.Collections.Concurrent;

            class C
            {
                private readonly ConcurrentDictionary<int, int> _cache = new();

                int GetSeed() => 1;

                int Get(int key, int argument)
                    => {|E128408:_cache.GetOrAdd(key, _ => argument + GetSeed())|};
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenLambdaIncrementsCapturedParameter()
    {
        return CodeFixTestRunner.NoFixAsync<ConcurrentDictionaryGetOrAddClosureAnalyzer, ConcurrentDictionaryGetOrAddClosureCodeFixProvider>(
            """
            using System.Collections.Concurrent;

            class C
            {
                int Get(ConcurrentDictionary<int, int> cache, int key, int argument)
                    => {|E128408:cache.GetOrAdd(key, _ => ++argument)|};
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenLambdaAssignsCapturedLocal()
    {
        return CodeFixTestRunner.NoFixAsync<ConcurrentDictionaryGetOrAddClosureAnalyzer, ConcurrentDictionaryGetOrAddClosureCodeFixProvider>(
            """
            using System.Collections.Concurrent;

            class C
            {
                int Get(ConcurrentDictionary<int, int> cache, int key)
                {
                    int value = 0;
                    return {|E128408:cache.GetOrAdd(key, _ =>
                    {
                        value = 1;
                        return value;
                    })|};
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenLambdaPassesCapturedLocalByRef()
    {
        return CodeFixTestRunner.NoFixAsync<ConcurrentDictionaryGetOrAddClosureAnalyzer, ConcurrentDictionaryGetOrAddClosureCodeFixProvider>(
            """
            using System.Collections.Concurrent;

            class C
            {
                static int Bump(ref int value)
                {
                    value++;
                    return value;
                }

                int Get(ConcurrentDictionary<int, int> cache, int key)
                {
                    int value = 0;
                    return {|E128408:cache.GetOrAdd(key, _ => Bump(ref value))|};
                }
            }
            """,
            options: CodeFixTestRunner.StrictWarnings);
    }
}
