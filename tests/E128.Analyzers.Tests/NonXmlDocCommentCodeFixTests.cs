using System.Threading.Tasks;
using E128.Analyzers.Style;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class NonXmlDocCommentCodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<NonXmlDocCommentAnalyzer, NonXmlDocCommentCodeFixProvider>(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_RemovesNonXmlDocComment()
    {
        return VerifyFixAsync(
            """
            class Foo
            {
                {|E128024:// This does something|}
                void DoSomething() { }
            }
            """,
            """
            class Foo
            {
                void DoSomething() { }
            }
            """);
    }
}
