using System.Threading.Tasks;
using E128.Analyzers.Design;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class TaskRunAsyncLambdaFixAdditionalCoverageTests
{
    private static Task VerifyNoFixAsync(string source)
    {
        return CodeFixTestRunner.NoFixAsync<TaskRunAsyncLambdaAnalyzer, TaskRunAsyncLambdaCodeFixProvider>(
            source,
            CodeFixTestRunner.StrictWarnings);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenLambdaLocalShadowsAVisibleField()
    {
        return VerifyNoFixAsync("""
            using System;
            using System.Threading.Tasks;
            class C
            {
                public int value = 1;
                async Task M()
                {
                    await {|E128036:Task.Run(async () =>
                    {
                        var value = 1;
                        Console.WriteLine(value);
                        await Task.Delay(1);
                    })|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenLambdaForeachVariableShadowsAVisibleField()
    {
        return VerifyNoFixAsync("""
            using System;
            using System.Threading.Tasks;
            class C
            {
                public int item = 1;
                async Task M(int[] items)
                {
                    await {|E128036:Task.Run(async () =>
                    {
                        foreach (var item in items)
                            Console.WriteLine(item);
                        await Task.Delay(1);
                    })|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenLambdaPatternVariableShadowsAVisibleField()
    {
        return VerifyNoFixAsync("""
            using System;
            using System.Threading.Tasks;
            class C
            {
                public int number = 1;
                async Task M(object value)
                {
                    await {|E128036:Task.Run(async () =>
                    {
                        if (value is int number)
                            Console.WriteLine(number);
                        await Task.Delay(1);
                    })|};
                }
            }
            """);
    }
}
