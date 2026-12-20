using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ComparerSetCollectionFixAdditionalCoverageTests
{
    private static readonly CodeFixTestOptions PreviewOptions = CodeFixTestRunner.StrictWarnings with
    {
        LanguageVersion = LanguageVersion.Preview,
    };

    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<ComparerSetConstructionAnalyzer, ComparerSetCollectionCodeFixProvider>(
            source,
            PreviewOptions);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenADoLoopFillsTheSet()
    {
        return VerifyNoFixAsync("""
            using System;
            using System.Collections.Generic;
            class C
            {
                void M(string[] items)
                {
                    var set = {|E128226:new HashSet<string>(StringComparer.OrdinalIgnoreCase)|};
                    var index = 0;
                    do
                    {
                        set.Add(items[index]);
                        index++;
                    } while (index < items.Length);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheLoopAddsAValueOtherThanItsIterationVariable()
    {
        return VerifyNoFixAsync("""
            using System;
            using System.Collections.Generic;
            class C
            {
                void M(string[] items, string other)
                {
                    var set = {|E128226:new HashSet<string>(StringComparer.OrdinalIgnoreCase)|};
                    foreach (var item in items)
                    {
                        set.Add(other);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTwoLoopsFillTheSet()
    {
        return VerifyNoFixAsync("""
            using System;
            using System.Collections.Generic;
            class C
            {
                void M(string[] first, string[] second)
                {
                    var set = {|E128226:new HashSet<string>(StringComparer.OrdinalIgnoreCase)|};
                    foreach (var item in first)
                        set.Add(item);
                    foreach (var item in second)
                        set.Add(item);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheLoopSourceIsNotAnIdentifier()
    {
        return VerifyNoFixAsync("""
            using System;
            using System.Collections.Generic;
            class C
            {
                void M(string[][] groups)
                {
                    var set = {|E128226:new HashSet<string>(StringComparer.OrdinalIgnoreCase)|};
                    foreach (var item in groups[0])
                        set.Add(item);
                }
            }
            """);
    }
}
