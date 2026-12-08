using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class NullTaskReturnAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<NullTaskReturnAnalyzer>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskOfTMethodReturnsNull()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                public Task<object> GetTaskObj()
                {
                    return {|E128321:null|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTaskMethodReturnsNull()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                public Task GetTask()
                {
                    return {|E128321:null|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenExpressionBodyReturnsNull()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                public Task GetTask() => {|E128321:null|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenReturnIsDefaultOfTaskType()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                public Task<object> GetTaskObj() => {|E128321:default(Task<object>)|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_EachNullBranchOfAConditional()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                public Task<object> GetTaskObj(bool b)
                {
                    return b ? {|E128321:default(Task<object>)|} : {|E128321:null|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_NullBranchOfAConditionalInStatementAndExpressionBodies()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                public Task First(bool flag)
                {
                    return flag
                        ? {|E128321:null|}
                        : Task.CompletedTask;
                }

                public Task Second(bool flag) =>
                    flag
                        ? {|E128321:null|}
                        : Task.CompletedTask;
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_NullArmOfASwitchExpression()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                public Task Pick(int value)
                {
                    return value switch
                    {
                        0 => {|E128321:null|},
                        _ => Task.CompletedTask
                    };
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_EveryNullReturn()
    {
        return VerifyAsync("""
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
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenNonAsyncAnonymousDelegateReturnsNull()
    {
        return VerifyAsync("""
            using System;
            using System.Threading.Tasks;

            class Test
            {
                public void Foo()
                {
                    Func<Task<object>> callback = delegate
                    {
                        return {|E128321:null|};
                    };
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenLambdaReturnsNull()
    {
        return VerifyAsync("""
            using System;
            using System.Threading.Tasks;

            class Test
            {
                public void Foo()
                {
                    Func<Task> callback = () => {|E128321:null|};
                    callback();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenNonAsyncLocalFunctionReturnsNull()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                public void Foo()
                {
                    Task<object> GetTaskObj()
                    {
                        return {|E128321:null|};
                    }

                    GetTaskObj();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenNullableContextTypesTheTaskAsNonNull()
    {
        return VerifyAsync("""
            #nullable enable
            using System.Threading.Tasks;

            class Test
            {
                public Task GetTask()
                {
                    return {|E128321:null|};
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMethodIsAsync()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                public async Task<object> GetTaskObj()
                {
                    return null;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAsyncAnonymousDelegateReturnsNull()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                public Task Foo()
                {
                    return Task.Run<object>(async delegate
                    {
                        return null;
                    });
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenAsyncLocalFunctionReturnsNull()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                public void Foo()
                {
                    async Task<object> GetTaskObj()
                    {
                        return null;
                    }

                    GetTaskObj();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenVariableHoldsNull()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                public Task<object> GetTaskObj()
                {
                    Task<object> o = null;
                    return o;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenReturnTypeIsNullableTask()
    {
        return VerifyAsync("""
            #nullable enable
            using System.Threading.Tasks;

            class Test
            {
                public Task? GetTask()
                {
                    return null;
                }

                public Task<int>? GetTaskOfInt()
                {
                    return null;
                }

                public Task<object?>? GetTaskOfNullableObject()
                {
                    return null;
                }

                public void LocalFunc()
                {
                    Task<object>? GetTaskObj()
                    {
                        return null;
                    }

                    GetTaskObj();
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenReturnTypeIsNotATask()
    {
        return VerifyAsync("""
            class Test
            {
                public object GetObject() => null;

                public string GetText()
                {
                    return null;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenMethodReturnsACompletedTask()
    {
        return VerifyAsync("""
            using System.Threading.Tasks;

            class Test
            {
                public Task GetTask() => Task.CompletedTask;

                public Task<object> GetTaskObj() => Task.FromResult<object>(null);
            }
            """);
    }
}
