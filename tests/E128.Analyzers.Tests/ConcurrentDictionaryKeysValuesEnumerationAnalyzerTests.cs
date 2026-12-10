using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ConcurrentDictionaryKeysValuesEnumerationAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenForeachReadsKeys()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryKeysValuesEnumerationAnalyzer>("""
                           using System.Collections.Concurrent;

                           class C
                           {
                               void M(ConcurrentDictionary<string, int> map)
                               {
                                   foreach (var key in {|E128331:map.Keys|})
                                   {
                                       _ = key;
                                   }
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLinqReadsValues()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryKeysValuesEnumerationAnalyzer>("""
                           using System.Collections.Concurrent;
                           using System.Linq;

                           class C
                           {
                               int M(ConcurrentDictionary<string, int> map)
                               {
                                   return {|E128331:map.Values|}.Where(value => value > 0).Count();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSnapshotIsStored()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryKeysValuesEnumerationAnalyzer>("""
                           using System.Collections.Concurrent;

                           class C
                           {
                               object M(ConcurrentDictionary<string, int> map)
                               {
                                   return map.Keys;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheCountDoesNotEnumerate()
    {
        return AnalyzerTestRunner.VerifyAsync<ConcurrentDictionaryKeysValuesEnumerationAnalyzer>("""
                           using System.Collections.Concurrent;
                           using System.Linq;

                           class C
                           {
                               int M(ConcurrentDictionary<string, int> map)
                               {
                                   return map.Keys.Count();
                               }
                           }
                           """);
    }
}
