using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class NullTaskReturnCodeFixProviderTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<NullTaskReturnAnalyzer, NullTaskReturnCodeFixProvider>(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReplacesNullWithFromResult_WhenTaskNamespaceIsNotImported()
    {
        return VerifyFixAsync(
            """
            class Test
            {
                public System.Threading.Tasks.Task<object> GetTaskObj()
                {
                    return {|E128321:null|};
                }
            }
            """,
            """
            class Test
            {
                public System.Threading.Tasks.Task<object> GetTaskObj()
                {
                    return System.Threading.Tasks.Task.FromResult<object>(null);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReplacesNullWithCompletedTask()
    {
        return VerifyFixAsync(
            """
            using System.Threading.Tasks;

            class Test
            {
                public Task GetTask()
                {
                    return {|E128321:null|};
                }
            }
            """,
            """
            using System.Threading.Tasks;

            class Test
            {
                public Task GetTask()
                {
                    return Task.CompletedTask;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReplacesNullInExpressionBodyWithCompletedTask()
    {
        return VerifyFixAsync(
            """
            using System.Threading.Tasks;

            class Test
            {
                public Task GetTask() => {|E128321:null|};
            }
            """,
            """
            using System.Threading.Tasks;

            class Test
            {
                public Task GetTask() => Task.CompletedTask;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReplacesNullInExpressionBodyWithFromResult()
    {
        return VerifyFixAsync(
            """
            using System.Threading.Tasks;

            class Test
            {
                public Task<object> GetTaskObj() => {|E128321:null|};
            }
            """,
            """
            using System.Threading.Tasks;

            class Test
            {
                public Task<object> GetTaskObj() => Task.FromResult<object>(null);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReplacesEveryNullReturn()
    {
        return VerifyFixAsync(
            """
            using System.Threading.Tasks;

            class Test
            {
                public Task<object> GetTaskObj(string s)
                {
                    if (string.IsNullOrEmpty(s))
                    {
                        return {|E128321:null|};
                    }

                    return {|E128321:null|};
                }
            }
            """,
            """
            using System.Threading.Tasks;

            class Test
            {
                public Task<object> GetTaskObj(string s)
                {
                    if (string.IsNullOrEmpty(s))
                    {
                        return Task.FromResult<object>(null);
                    }

                    return Task.FromResult<object>(null);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task KeepsTheFullGenericArgument()
    {
        return VerifyFixAsync(
            """
            using System.Collections.Generic;
            using System.Threading.Tasks;

            class Test
            {
                public Task<Dictionary<int, List<object>>> GetTaskObj()
                {
                    return {|E128321:null|};
                }
            }
            """,
            """
            using System.Collections.Generic;
            using System.Threading.Tasks;

            class Test
            {
                public Task<Dictionary<int, List<object>>> GetTaskObj()
                {
                    return Task.FromResult<Dictionary<int, List<object>>>(null);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UsesDefault_WhenResultIsAValueType()
    {
        return VerifyFixAsync(
            """
            using System.Threading.Tasks;

            class Test
            {
                public Task<int> GetTaskInt() => {|E128321:null|};
            }
            """,
            """
            using System.Threading.Tasks;

            class Test
            {
                public Task<int> GetTaskInt() => Task.FromResult<int>(default);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReplacesBothNullBranchesOfAConditional()
    {
        return VerifyFixAsync(
            """
            using System.Threading.Tasks;

            class Test
            {
                public Task<object> GetTaskObj(bool b)
                {
                    return b ? {|E128321:default(Task<object>)|} : {|E128321:null|};
                }
            }
            """,
            """
            using System.Threading.Tasks;

            class Test
            {
                public Task<object> GetTaskObj(bool b)
                {
                    return b ? Task.FromResult<object>(null) : Task.FromResult<object>(null);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReplacesNullInALambda()
    {
        return VerifyFixAsync(
            """
            using System;
            using System.Threading.Tasks;

            class Test
            {
                public Func<Task<object>> Factory() => () => {|E128321:null|};
            }
            """,
            """
            using System;
            using System.Threading.Tasks;

            class Test
            {
                public Func<Task<object>> Factory() => () => Task.FromResult<object>(null);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task KeepsTheNullableAnnotationOfTheResult()
    {
        return VerifyFixAsync(
            """
            #nullable enable
            using System.Threading.Tasks;

            class Test
            {
                public Task<object?> GetTaskObj() => {|E128321:null|};
            }
            """,
            """
            #nullable enable
            using System.Threading.Tasks;

            class Test
            {
                public Task<object?> GetTaskObj() => Task.FromResult<object?>(null);
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenNullableContextForbidsANullResult()
    {
        return CodeFixTestRunner.NoFixAsync<NullTaskReturnAnalyzer, NullTaskReturnCodeFixProvider>(
            """
            #nullable enable
            using System.Threading.Tasks;

            class Test
            {
                public Task<string> GetTaskText() => {|E128321:null|};
            }
            """);
    }
}
