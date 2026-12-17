using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class NonGenericEnumeratorBoxingAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new NonGenericEnumeratorBoxingAnalyzer();

        _ = Assert.Throws<System.ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_ForEachOverNonGenericEnumerable()
    {
        return AnalyzerTestRunner.VerifyAsync<NonGenericEnumeratorBoxingAnalyzer>("""
            using System.Collections;

            class C
            {
                int M(IEnumerable values)
                {
                    var count = 0;
                    foreach (var value in {|E128409:values|})
                    {
                        count++;
                    }

                    return count;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_MoveNextOnNonGenericEnumerator()
    {
        return AnalyzerTestRunner.VerifyAsync<NonGenericEnumeratorBoxingAnalyzer>("""
            using System.Collections;

            class C
            {
                bool M(IEnumerator enumerator)
                {
                    return {|E128409:enumerator.MoveNext()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_ForEachOverGenericEnumerable()
    {
        return AnalyzerTestRunner.VerifyAsync<NonGenericEnumeratorBoxingAnalyzer>("""
            using System.Collections.Generic;

            class C
            {
                int M(IEnumerable<int> values)
                {
                    var count = 0;
                    foreach (var value in values)
                    {
                        count += value;
                    }

                    return count;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_MoveNextOnGenericEnumerator()
    {
        return AnalyzerTestRunner.VerifyAsync<NonGenericEnumeratorBoxingAnalyzer>("""
            using System.Collections.Generic;

            class C
            {
                bool M(IEnumerator<int> enumerator)
                {
                    return enumerator.MoveNext();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCustomTypeSharesMoveNextName()
    {
        return AnalyzerTestRunner.VerifyAsync<NonGenericEnumeratorBoxingAnalyzer>("""
            class Cursor
            {
                public bool MoveNext() => true;
            }

            class C
            {
                bool M(Cursor cursor)
                {
                    return cursor.MoveNext();
                }
            }
            """);
    }
}
