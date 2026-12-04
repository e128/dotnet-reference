using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ToCharArrayCopyCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<ToCharArrayCopyAnalyzer, ToCharArrayCodeFixProvider>(source, fixedCode);
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<ToCharArrayCopyAnalyzer, ToCharArrayCodeFixProvider>(code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_DropsTheCallFromAForeachSource()
    {
        return VerifyFixAsync(
            """
            class C
            {
                int M(string value)
                {
                    int total = 0;
                    foreach (char c in {|E128212:value.ToCharArray()|})
                    {
                        total += c;
                    }

                    return total;
                }
            }
            """,
            """
            class C
            {
                int M(string value)
                {
                    int total = 0;
                    foreach (char c in value)
                    {
                        total += c;
                    }

                    return total;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_DropsTheCallFromAnElementAccessReceiver()
    {
        return VerifyFixAsync(
            """
            class C
            {
                char M(string value, int index)
                {
                    return {|E128212:value.ToCharArray()|}[index];
                }
            }
            """,
            """
            class C
            {
                char M(string value, int index)
                {
                    return value[index];
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheResultIsStoredInALocal()
    {
        return VerifyNoFixAsync("""
                                class C
                                {
                                    char[] M(string value)
                                    {
                                        return value.ToCharArray();
                                    }
                                }
                                """);
    }
}
