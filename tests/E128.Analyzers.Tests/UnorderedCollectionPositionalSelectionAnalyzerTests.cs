using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class UnorderedCollectionPositionalSelectionAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenFirstReadsDictionaryValues()
    {
        return AnalyzerTestRunner.VerifyAsync<UnorderedCollectionPositionalSelectionAnalyzer>("""
                           using System.Collections.Generic;
                           using System.Linq;

                           class C
                           {
                               int M(Dictionary<string, int> map)
                               {
                                   return {|E128329:map.Values.First()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLastReadsASet()
    {
        return AnalyzerTestRunner.VerifyAsync<UnorderedCollectionPositionalSelectionAnalyzer>("""
                           using System.Collections.Generic;
                           using System.Linq;

                           class C
                           {
                               string M(HashSet<string> values)
                               {
                                   return {|E128329:values.Last()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenElementAtReadsDictionaryKeys()
    {
        return AnalyzerTestRunner.VerifyAsync<UnorderedCollectionPositionalSelectionAnalyzer>("""
                           using System.Collections.Generic;
                           using System.Linq;

                           class C
                           {
                               string M(Dictionary<string, int> map)
                               {
                                   return {|E128329:map.Keys.ElementAt(0)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheChainOrdersFirst()
    {
        return AnalyzerTestRunner.VerifyAsync<UnorderedCollectionPositionalSelectionAnalyzer>("""
                           using System.Collections.Generic;
                           using System.Linq;

                           class C
                           {
                               int M(Dictionary<string, int> map)
                               {
                                   return map.Values.OrderBy(value => value).First();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSourceIsAList()
    {
        return AnalyzerTestRunner.VerifyAsync<UnorderedCollectionPositionalSelectionAnalyzer>("""
                           using System.Collections.Generic;
                           using System.Linq;

                           class C
                           {
                               int M(List<int> values)
                               {
                                   return values.First();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSourceIsASortedDictionary()
    {
        return AnalyzerTestRunner.VerifyAsync<UnorderedCollectionPositionalSelectionAnalyzer>("""
                           using System.Collections.Generic;
                           using System.Linq;

                           class C
                           {
                               int M(SortedDictionary<string, int> map)
                               {
                                   return map.Values.First();
                               }
                           }
                           """);
    }
}
