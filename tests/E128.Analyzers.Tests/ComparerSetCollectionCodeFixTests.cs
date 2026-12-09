using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ComparerSetCollectionCodeFixTests
{
    private static readonly CodeFixTestOptions PreviewOptions = CodeFixTestRunner.StrictWarnings with { LanguageVersion = LanguageVersion.Preview };

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<ComparerSetConstructionAnalyzer, ComparerSetCollectionCodeFixProvider>(source, fixedCode, options: PreviewOptions);
    }

    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<ComparerSetConstructionAnalyzer, ComparerSetCollectionCodeFixProvider>(source, PreviewOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ForeachFill_BecomesACollectionExpression()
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
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TargetTypedCreation_KeepsItsType()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Collections.Generic;
            class C
            {
                void M(string[] items)
                {
                    HashSet<string> set = {|E128226:new(StringComparer.OrdinalIgnoreCase)|};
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
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheLoopBodyHoldsMoreThanTheAdd()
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
                        set.Add(item);
                        Console.WriteLine(item);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheAddSitsInsideALambda()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using System.Collections.Generic;
            class C
            {
                void M(string[] items)
                {
                    var callbacks = new List<Action>();
                    var set = {|E128226:new HashSet<string>(StringComparer.OrdinalIgnoreCase)|};
                    foreach (var item in items)
                    {
                        callbacks.Add(() => set.Add(item));
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAWhileLoopFillsTheSet()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using System.Collections.Generic;
            class C
            {
                void M(string[] items)
                {
                    var index = 0;
                    var set = {|E128226:new HashSet<string>(StringComparer.OrdinalIgnoreCase)|};
                    while (index < items.Length)
                    {
                        set.Add(items[index]);
                        index++;
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheFillLoopIsBraceless()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using System.Collections.Generic;
            class C
            {
                void M(string[] items, bool flag)
                {
                    var set = {|E128226:new HashSet<string>(StringComparer.OrdinalIgnoreCase)|};
                    if (flag)
                        foreach (var item in items)
                            set.Add(item);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheFillLoopIsNestedInAnotherLoop()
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
                    for (var round = 0; round < 2; round++)
                    {
                        foreach (var item in items)
                        {
                            set.Add(item);
                        }
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheSourceLocalIsDeclaredAfterTheSet()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using System.Collections.Generic;
            class C
            {
                void M(string[] values)
                {
                    var set = {|E128226:new HashSet<string>(StringComparer.OrdinalIgnoreCase)|};
                    var items = values;
                    foreach (var item in items)
                    {
                        set.Add(item);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheSetIsReadBeforeTheFillLoop()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using System.Collections.Generic;
            class C
            {
                int M(string[] items)
                {
                    var set = {|E128226:new HashSet<string>(StringComparer.OrdinalIgnoreCase)|};
                    var before = set.Count;
                    foreach (var item in items)
                    {
                        set.Add(item);
                    }

                    return before;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_BelowCSharp15()
    {
        return CodeFixTestRunner.NoFixAsync<ComparerSetConstructionAnalyzer, ComparerSetCollectionCodeFixProvider>(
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
                        set.Add(item);
                    }
                }
            }
            """,
            new CodeFixTestOptions { LanguageVersion = LanguageVersion.CSharp14 });
    }
}
