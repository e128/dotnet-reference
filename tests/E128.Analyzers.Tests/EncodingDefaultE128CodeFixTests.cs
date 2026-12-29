using System.Threading.Tasks;
using E128.Analyzers.Style;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class EncodingDefaultE128CodeFixTests
{
    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<EncodingDefaultAnalyzer, EncodingDefaultCodeFixProvider>(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task EncodingDefault_CodeFix_ReplacesWithBomlessUtf8()
    {
        const string source = """
                              using System.Text;
                              class C
                              {
                                  void M()
                                  {
                                      var bytes = {|E128006:Encoding.Default|}.GetBytes("test");
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System.Text;
                                 class C
                                 {
                                     void M()
                                     {
                                         var bytes = ((global::System.Text.Encoding)new global::System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false)).GetBytes("test");
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task EncodingDefault_CodeFix_PreservesBomlessFileOutput()
    {
        const string source = """
                              class C
                              {
                                  void M(string path)
                                  {
                                      System.IO.File.WriteAllText(path, "test", {|E128006:System.Text.Encoding.Default|});
                                  }
                              }
                              """;

        const string fixedCode = """
                                 class C
                                 {
                                     void M(string path)
                                     {
                                         System.IO.File.WriteAllText(path, "test", ((global::System.Text.Encoding)new global::System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false)));
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task EncodingDefault_CodeFix_DeclinesWhenReplacementWouldDropAComment()
    {
        return CodeFixTestRunner.NoFixAsync<EncodingDefaultAnalyzer, EncodingDefaultCodeFixProvider>("""
            using System.Text;
            class C
            {
                Encoding M() => {|E128006:Encoding /* keep this note */ .Default|};
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task EncodingDefault_CodeFix_AcceptsLineBreaksWithinTheAccess()
    {
        const string source = """
            using System.Text;
            class C
            {
                Encoding M() => {|E128006:Encoding
                    .Default|};
            }
            """;
        const string fixedCode = """
            using System.Text;
            class C
            {
                Encoding M() => ((global::System.Text.Encoding)new global::System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            }
            """;
        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task MultipleOccurrences_FixAll_ReplacesAll()
    {
        const string source = """
                              using System.Text;
                              class C
                              {
                                  void M()
                                  {
                                      var a = {|E128006:Encoding.Default|}.GetBytes("x");
                                      var b = {|E128006:Encoding.Default|}.GetString(new byte[] { 0 });
                                  }
                              }
                              """;

        const string fixedCode = """
                                 using System.Text;
                                 class C
                                 {
                                     void M()
                                     {
                                         var a = ((global::System.Text.Encoding)new global::System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false)).GetBytes("x");
                                         var b = ((global::System.Text.Encoding)new global::System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false)).GetString(new byte[] { 0 });
                                     }
                                 }
                                 """;

        return VerifyFixAsync(source, fixedCode);
    }
}
