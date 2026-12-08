using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RegexInstanceHoistCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<RegexInstanceInLoopAnalyzer, RegexInstanceHoistCodeFixProvider>(source, fixedCode);
    }

    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<RegexInstanceInLoopAnalyzer, RegexInstanceHoistCodeFixProvider>(source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PatternOnlyCreation_MovesWithItsDeclaration()
    {
        return VerifyFixAsync(
            """
            using System.Collections.Generic;
            using System.Text.RegularExpressions;
            class C
            {
                void M(IReadOnlyList<string> inputs, string pattern)
                {
                    foreach (string input in inputs)
                    {
                        var regex = {|E128210:new Regex(pattern)|};
                        regex.IsMatch(input);
                    }
                }
            }
            """,
            """
            using System.Collections.Generic;
            using System.Text.RegularExpressions;
            class C
            {
                void M(IReadOnlyList<string> inputs, string pattern)
                {
                    var regex = new Regex(pattern);
                    foreach (string input in inputs)
                    {
                        regex.IsMatch(input);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task OptionsCreation_MovesWithItsDeclaration()
    {
        return VerifyFixAsync(
            """
            using System.Collections.Generic;
            using System.Text.RegularExpressions;
            class C
            {
                void M(IReadOnlyList<string> inputs, string pattern)
                {
                    foreach (string input in inputs)
                    {
                        var regex = {|E128210:new Regex(pattern, RegexOptions.Compiled)|};
                        regex.IsMatch(input);
                    }
                }
            }
            """,
            """
            using System.Collections.Generic;
            using System.Text.RegularExpressions;
            class C
            {
                void M(IReadOnlyList<string> inputs, string pattern)
                {
                    var regex = new Regex(pattern, RegexOptions.Compiled);
                    foreach (string input in inputs)
                    {
                        regex.IsMatch(input);
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheLoopReassignsAReadLocal()
    {
        return VerifyNoFixAsync(
            """
            using System.Collections.Generic;
            using System.Text.RegularExpressions;
            class C
            {
                void M(IReadOnlyList<string> inputs, string pattern)
                {
                    foreach (string input in inputs)
                    {
                        Take(out pattern);
                        var regex = {|E128210:new Regex(pattern)|};
                        regex.IsMatch(input);
                    }
                }

                static void Take(out string value)
                {
                    value = "x";
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheCreationResultIsDiscarded()
    {
        return VerifyNoFixAsync(
            """
            using System.Collections.Generic;
            using System.Text.RegularExpressions;
            class C
            {
                void M(IReadOnlyList<string> inputs, string pattern)
                {
                    foreach (string input in inputs)
                    {
                        {|E128210:new Regex(pattern)|};
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheLoopLocalIsCapturedByALambda()
    {
        return VerifyNoFixAsync(
            """
            using System;
            using System.Collections.Generic;
            using System.Text.RegularExpressions;
            class C
            {
                void M(IReadOnlyList<string> inputs, string pattern)
                {
                    var callbacks = new List<Action>();
                    foreach (string input in inputs)
                    {
                        var regex = {|E128210:new Regex(pattern)|};
                        callbacks.Add(() => regex.IsMatch(input));
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheCreationReadsAPatternVariableDeclaredInTheLoop()
    {
        return VerifyNoFixAsync(
            """
            using System.Collections.Generic;
            using System.Text.RegularExpressions;
            class C
            {
                void M(IReadOnlyList<object> items)
                {
                    foreach (object item in items)
                    {
                        if (item is string pattern && {|E128210:new Regex(pattern)|}.IsMatch("x"))
                        {
                            continue;
                        }
                    }
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheCreationReadsAnOutVariableDeclaredInTheLoop()
    {
        return VerifyNoFixAsync(
            """
            using System.Collections.Generic;
            using System.Text.RegularExpressions;
            class C
            {
                void M(IReadOnlyList<string> inputs)
                {
                    foreach (string input in inputs)
                    {
                        if (Take(out var options) && {|E128210:new Regex("a", options)|}.IsMatch(input))
                        {
                            continue;
                        }
                    }
                }

                static bool Take(out RegexOptions value)
                {
                    value = RegexOptions.None;
                    return true;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheLoopAssignsAMemberOfAReadObject()
    {
        return VerifyNoFixAsync(
            """
            using System.Collections.Generic;
            using System.Text.RegularExpressions;
            class Config
            {
                public string Pattern = "a";
            }

            class C
            {
                void M(IReadOnlyList<string> inputs, Config config)
                {
                    foreach (string input in inputs)
                    {
                        config.Pattern = input;
                        var regex = {|E128210:new Regex(config.Pattern)|};
                        regex.IsMatch(input);
                    }
                }
            }
            """);
    }
}
