using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RedundantMaterializationAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenToListCopiesAList()
    {
        return AnalyzerTestRunner.VerifyAsync<RedundantMaterializationAnalyzer>("""
                           using System.Collections.Generic;
                           using System.Linq;

                           class C
                           {
                               List<int> M(List<int> values)
                               {
                                   return {|E128342:values.ToList()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenToArrayCopiesAnArray()
    {
        return AnalyzerTestRunner.VerifyAsync<RedundantMaterializationAnalyzer>("""
                           using System.Linq;

                           class C
                           {
                               int[] M(int[] values)
                               {
                                   return {|E128342:values.ToArray()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSourceIsLazy()
    {
        return AnalyzerTestRunner.VerifyAsync<RedundantMaterializationAnalyzer>("""
                           using System.Collections.Generic;
                           using System.Linq;

                           class C
                           {
                               List<int> M(IEnumerable<int> values)
                               {
                                   return values.ToList();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheSourceIsAnotherType()
    {
        return AnalyzerTestRunner.VerifyAsync<RedundantMaterializationAnalyzer>("""
                           using System.Collections.Generic;
                           using System.Linq;

                           class C
                           {
                               int[] M(List<int> values)
                               {
                                   return values.ToArray();
                               }
                           }
                           """);
    }
}
