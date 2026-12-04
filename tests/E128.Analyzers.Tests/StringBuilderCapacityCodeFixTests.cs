using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class StringBuilderCapacityCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<StringBuilderCapacityAnalyzer, StringBuilderCapacityCodeFixProvider>(source, fixedCode);
    }

    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<StringBuilderCapacityAnalyzer, StringBuilderCapacityCodeFixProvider>(source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ForeachAppend_PassesTheSourceCount()
    {
        return VerifyFixAsync(
            """
            using System.Collections.Generic;
            using System.Text;
            class C
            {
                string M(IReadOnlyList<string> items)
                {
                    var builder = {|E128215:new StringBuilder()|};
                    foreach (string item in items)
                    {
                        builder.Append(item);
                    }

                    return builder.ToString();
                }
            }
            """,
            """
            using System.Collections.Generic;
            using System.Text;
            class C
            {
                string M(IReadOnlyList<string> items)
                {
                    var builder = new StringBuilder(items.Count);
                    foreach (string item in items)
                    {
                        builder.Append(item);
                    }

                    return builder.ToString();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ForAppendLine_PassesTheConditionBound()
    {
        return VerifyFixAsync(
            """
            using System.Collections.Generic;
            using System.Text;
            class C
            {
                string M(IReadOnlyList<string> items)
                {
                    var builder = {|E128215:new StringBuilder()|};
                    for (int i = 0; i < items.Count; i++)
                    {
                        builder.AppendLine(items[i]);
                    }

                    return builder.ToString();
                }
            }
            """,
            """
            using System.Collections.Generic;
            using System.Text;
            class C
            {
                string M(IReadOnlyList<string> items)
                {
                    var builder = new StringBuilder(items.Count);
                    for (int i = 0; i < items.Count; i++)
                    {
                        builder.AppendLine(items[i]);
                    }

                    return builder.ToString();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task TwoBuilders_FixAllFillsBoth()
    {
        return VerifyFixAsync(
            """
            using System.Collections.Generic;
            using System.Text;
            class C
            {
                string M(IReadOnlyList<string> items)
                {
                    var builder = {|E128215:new StringBuilder()|};
                    foreach (string item in items)
                    {
                        builder.Append(item);
                    }

                    var other = {|E128215:new StringBuilder()|};
                    foreach (string item in items)
                    {
                        other.AppendLine(item);
                    }

                    return builder.ToString() + other.ToString();
                }
            }
            """,
            """
            using System.Collections.Generic;
            using System.Text;
            class C
            {
                string M(IReadOnlyList<string> items)
                {
                    var builder = new StringBuilder(items.Count);
                    foreach (string item in items)
                    {
                        builder.Append(item);
                    }

                    var other = new StringBuilder(items.Count);
                    foreach (string item in items)
                    {
                        other.AppendLine(item);
                    }

                    return builder.ToString() + other.ToString();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheCountSourceIsAMethodCall()
    {
        return VerifyNoFixAsync(
            """
            using System.Text;
            class C
            {
                string M()
                {
                    var builder = new StringBuilder();
                    foreach (string item in GetItems())
                    {
                        builder.Append(item);
                    }

                    return builder.ToString();
                }

                static System.Collections.Generic.IReadOnlyList<string> GetItems() => [];
            }
            """);
    }
}
