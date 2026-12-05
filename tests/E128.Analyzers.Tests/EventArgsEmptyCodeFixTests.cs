using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class EventArgsEmptyCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<EventArgsEmptyAllocationAnalyzer, EventArgsEmptyCodeFixProvider>(
            source,
            fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesTheUnqualifiedConstructor()
    {
        return VerifyFixAsync(
            """
            using System;
            class C
            {
                void M()
                {
                    _ = {|E128276:new EventArgs()|};
                }
            }
            """,
            """
            using System;
            class C
            {
                void M()
                {
                    _ = EventArgs.Empty;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_KeepsTheQualifiedType()
    {
        return VerifyFixAsync(
            """
            class C
            {
                void M()
                {
                    _ = {|E128276:new System.EventArgs()|};
                }
            }
            """,
            """
            class C
            {
                void M()
                {
                    _ = System.EventArgs.Empty;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesTheTargetTypedConstructor()
    {
        return VerifyFixAsync(
            """
            using System;
            class C
            {
                EventArgs M()
                {
                    return {|E128276:new()|};
                }
            }
            """,
            """
            using System;
            class C
            {
                EventArgs M()
                {
                    return EventArgs.Empty;
                }
            }
            """);
    }
}
