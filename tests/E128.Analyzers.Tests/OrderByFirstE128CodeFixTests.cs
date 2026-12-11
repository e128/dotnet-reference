using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class OrderByFirstE128CodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<OrderByFirstAnalyzer, OrderByFirstCodeFixProvider>(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesOrderByFirst_WithMinBy()
    {
        return VerifyFixAsync(
            """
            using System.Collections.Generic;
            using System.Linq;
            class C
            {
                void M()
                {
                    var list = new List<int> { 3, 1, 2 };
                    var x = {|E128009:list.OrderBy(i => i).First()|};
                }
            }
            """,
            """
            using System.Collections.Generic;
            using System.Linq;
            class C
            {
                void M()
                {
                    var list = new List<int> { 3, 1, 2 };
                    var x = list.MinBy(i => i);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesOrderByDescendingFirst_WithMaxBy()
    {
        return VerifyFixAsync(
            """
            using System.Collections.Generic;
            using System.Linq;
            class C
            {
                void M()
                {
                    var list = new List<int> { 3, 1, 2 };
                    var x = {|E128009:list.OrderByDescending(i => i).First()|};
                }
            }
            """,
            """
            using System.Collections.Generic;
            using System.Linq;
            class C
            {
                void M()
                {
                    var list = new List<int> { 3, 1, 2 };
                    var x = list.MaxBy(i => i);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesOrderByFirstOrDefault_WithMinBy()
    {
        return VerifyFixAsync(
            """
            using System.Collections.Generic;
            using System.Linq;
            class C
            {
                void M()
                {
                    var list = new List<int> { 3, 1, 2 };
                    var x = {|E128009:list.OrderBy(i => i).FirstOrDefault()|};
                }
            }
            """,
            """
            using System.Collections.Generic;
            using System.Linq;
            class C
            {
                void M()
                {
                    var list = new List<int> { 3, 1, 2 };
                    var x = list.MinBy(i => i);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForFirstOverAReferenceType()
    {
        return CodeFixTestRunner.NoFixAsync<OrderByFirstAnalyzer, OrderByFirstCodeFixProvider>("""
            using System.Collections.Generic;
            using System.Linq;
            class Item
            {
                public int Rank { get; set; }
            }

            class C
            {
                void M()
                {
                    var list = new List<Item>();
                    var x = {|E128009:list.OrderBy(i => i.Rank).First()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_ForAReferenceTypeKey()
    {
        return CodeFixTestRunner.NoFixAsync<OrderByFirstAnalyzer, OrderByFirstCodeFixProvider>("""
            using System.Collections.Generic;
            using System.Linq;
            class C
            {
                void M()
                {
                    var list = new List<int> { 3, 1, 2 };
                    var x = {|E128009:list.OrderBy(i => i.ToString()).FirstOrDefault()|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ForFirstOrDefaultOverAReferenceType()
    {
        return VerifyFixAsync(
            """
            using System.Collections.Generic;
            using System.Linq;
            class Item
            {
                public int Rank { get; set; }
            }

            class C
            {
                void M()
                {
                    var list = new List<Item>();
                    var x = {|E128009:list.OrderBy(i => i.Rank).FirstOrDefault()|};
                }
            }
            """,
            """
            using System.Collections.Generic;
            using System.Linq;
            class Item
            {
                public int Rank { get; set; }
            }

            class C
            {
                void M()
                {
                    var list = new List<Item>();
                    var x = list.MinBy(i => i.Rank);
                }
            }
            """);
    }
}
