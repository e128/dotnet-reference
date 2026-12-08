using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DeadFieldStoreCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<DeadFieldStoreAnalyzer, DeadFieldStoreCodeFixProvider>(source, fixedCode);
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<DeadFieldStoreAnalyzer, DeadFieldStoreCodeFixProvider>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_DeletesALiteralDeadStore()
    {
        return VerifyFixAsync(
            """
            class C
            {
                private int _value;

                void M()
                {
                    {|E128250:_value = 1|};
                    _value = 2;
                    Use(_value);
                }

                static void Use(int value)
                {
                }
            }
            """,
            """
            class C
            {
                private int _value;

                void M()
                {
                    _value = 2;
                    Use(_value);
                }

                static void Use(int value)
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_DeletesAnIdentifierDeadStore()
    {
        return VerifyFixAsync(
            """
            class C
            {
                private int _value;

                void M(int initial)
                {
                    {|E128250:_value = initial|};
                    _value = 2;
                    Use(_value);
                }

                static void Use(int value)
                {
                }
            }
            """,
            """
            class C
            {
                private int _value;

                void M(int initial)
                {
                    _value = 2;
                    Use(_value);
                }

                static void Use(int value)
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_DeletesBothSequentialDeadStores()
    {
        return VerifyFixAsync(
            """
            class C
            {
                private int _value;

                void M()
                {
                    {|E128250:_value = 1|};
                    {|E128250:_value = 2|};
                    _value = 3;
                    Use(_value);
                }

                static void Use(int value)
                {
                }
            }
            """,
            """
            class C
            {
                private int _value;

                void M()
                {
                    _value = 3;
                    Use(_value);
                }

                static void Use(int value)
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenAnotherInstanceStoreFollowsACopyOfTheSameField()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                private object _data;

                void Steal(C other)
                {
                    _data = other._data;
                    other._data = null;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_DeletesTheDeadStoreBeforeAnotherInstanceStore()
    {
        return VerifyFixAsync(
            """
            class C
            {
                private int _value;

                void M(C other)
                {
                    {|E128250:_value = 1|};
                    _value = 2;
                    other._value = 3;
                }
            }
            """,
            """
            class C
            {
                private int _value;

                void M(C other)
                {
                    _value = 2;
                    other._value = 3;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheRightSideReadsAProperty()
    {
        return VerifyNoFixAsync(
            """
            static class Config
            {
                public static int Value => 1;
            }

            class C
            {
                private int _value;

                void M()
                {
                    {|E128250:_value = Config.Value|};
                    _value = 2;
                    Use(_value);
                }

                static void Use(int value)
                {
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheOverwriteRightSideCarriesAnInvocation()
    {
        return VerifyNoFixAsync(
            """
            class C
            {
                private int _value;

                void M()
                {
                    _value = 1;
                    _value = Compute();
                    Use(_value);
                }

                static int Compute() => 1;

                static void Use(int value)
                {
                }
            }
            """);
    }
}
