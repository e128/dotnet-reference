using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraComparerSetTests
{
    private static readonly CodeFixTestOptions PreviewOptions = CodeFixTestRunner.StrictWarnings with
    {
        LanguageVersion = LanguageVersion.Preview,
    };

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<ComparerSetConstructionAnalyzer, ComparerSetCollectionCodeFixProvider>(
            source,
            fixedCode,
            options: PreviewOptions);
    }

    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<ComparerSetConstructionAnalyzer, ComparerSetCollectionCodeFixProvider>(
            source,
            PreviewOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_WhenTheSourceLocalIsDeclaredBeforeTheSet()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Collections.Generic;
            class C
            {
                void M()
                {
                    var items = new[] { "a", "b" };
                    var set = {|E128226:new HashSet<string>(StringComparer.OrdinalIgnoreCase)|};
                    foreach (var item in items)
                    {
                        set.Add(item);
                    }
                }
            }
            """,
            """
            using System;
            using System.Collections.Generic;
            class C
            {
                void M()
                {
                    var items = new[] { "a", "b" };
                    HashSet<string> set = [with(StringComparer.OrdinalIgnoreCase), .. items];
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_WhenAnUnrelatedLocalSitsBetweenTheSetAndLoop()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Collections.Generic;
            class C
            {
                void M(string[] items)
                {
                    var set = {|E128226:new HashSet<string>(StringComparer.OrdinalIgnoreCase)|};
                    Console.WriteLine(items.Length);
                    foreach (var item in items)
                    {
                        set.Add(item);
                    }
                }
            }
            """,
            """
            using System;
            using System.Collections.Generic;
            class C
            {
                void M(string[] items)
                {
                    HashSet<string> set = [with(StringComparer.OrdinalIgnoreCase), .. items];
                    Console.WriteLine(items.Length);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_WhenTheDeclaredTypeIsAnAlias()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Collections.Generic;
            using MySet = System.Collections.Generic.HashSet<string>;
            class C
            {
                void M(string[] items)
                {
                    MySet set = {|E128226:new MySet(StringComparer.OrdinalIgnoreCase)|};
                    foreach (var item in items)
                    {
                        set.Add(item);
                    }
                }
            }
            """,
            """
            using System;
            using System.Collections.Generic;
            using MySet = System.Collections.Generic.HashSet<string>;
            class C
            {
                void M(string[] items)
                {
                    MySet set = [with(StringComparer.OrdinalIgnoreCase), .. items];
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheLoopBlockHoldsOnlyANonExpressionStatement()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using System.Collections.Generic;
            class C
            {
                void M(string[] items)
                {
                    var set = {|E128226:new HashSet<string>(StringComparer.OrdinalIgnoreCase)|};
                    foreach (var item in items)
                    {
                        if (item.Length > 0)
                        {
                            set.Add(item);
                        }
                    }
                }
            }
            """);
    }
}
