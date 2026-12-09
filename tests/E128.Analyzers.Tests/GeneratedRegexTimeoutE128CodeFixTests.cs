using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class GeneratedRegexTimeoutE128CodeFixTests
{
    private const string PartialImpl = "    private static partial System.Text.RegularExpressions.Regex DigitsOnly() => null!;";

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<GeneratedRegexAnalyzer, GeneratedRegexTimeoutCodeFixProvider>(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NamedArgument_OffersNoFix()
    {
        const string source = $$"""
                       using System.Text.RegularExpressions;
                       partial class C
                       {
                           [{|E128011:GeneratedRegex(pattern: @"\d+")|}]
                           private static partial Regex DigitsOnly();
                           {{PartialImpl}}
                       }
                       """;

        return CodeFixTestRunner.NoFixAsync<GeneratedRegexAnalyzer, GeneratedRegexTimeoutCodeFixProvider>(source);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PatternOnly_InsertsOptionsAndTimeout()
    {
        const string source = $$"""
                       using System.Text.RegularExpressions;
                       partial class C
                       {
                           [{|E128011:GeneratedRegex(@"\d+")|}]
                           private static partial Regex DigitsOnly();
                           {{PartialImpl}}
                       }
                       """;

        const string fixedCode = $$"""
                          using System.Text.RegularExpressions;
                          using System.Threading;

                          partial class C
                          {
                              [GeneratedRegex(@"\d+", RegexOptions.None, Timeout.Infinite)]
                              private static partial Regex DigitsOnly();
                              {{PartialImpl}}
                          }
                          """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task PatternAndOptions_AppendsTimeout()
    {
        const string source = $$"""
                       using System.Text.RegularExpressions;
                       partial class C
                       {
                           [{|E128011:GeneratedRegex(@"\d+", RegexOptions.None)|}]
                           private static partial Regex DigitsOnly();
                           {{PartialImpl}}
                       }
                       """;

        const string fixedCode = $$"""
                          using System.Text.RegularExpressions;
                          using System.Threading;

                          partial class C
                          {
                              [GeneratedRegex(@"\d+", RegexOptions.None, Timeout.Infinite)]
                              private static partial Regex DigitsOnly();
                              {{PartialImpl}}
                          }
                          """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task UsingAlreadyPresent_DoesNotDuplicate()
    {
        const string source = $$"""
                       using System.Text.RegularExpressions;
                       using System.Threading;
                       partial class C
                       {
                           [{|E128011:GeneratedRegex(@"\d+")|}]
                           private static partial Regex DigitsOnly();
                           {{PartialImpl}}
                       }
                       """;

        const string fixedCode = $$"""
                          using System.Text.RegularExpressions;
                          using System.Threading;
                          partial class C
                          {
                              [GeneratedRegex(@"\d+", RegexOptions.None, Timeout.Infinite)]
                              private static partial Regex DigitsOnly();
                              {{PartialImpl}}
                          }
                          """;

        return VerifyFixAsync(source, fixedCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheAttributeAlreadyUsesANamedArgument()
    {
        const string source = $$"""
                                using System.Text.RegularExpressions;
                                partial class C
                                {
                                    [{|E128011:GeneratedRegex(@"\d+", options: RegexOptions.None)|}]
                                    private static partial Regex DigitsOnly();
                                    {{PartialImpl}}
                                }
                                """;

        // A positional argument cannot follow a named one, so the appended pair would not compile.
        return CodeFixTestRunner.RunAsync<GeneratedRegexAnalyzer, GeneratedRegexTimeoutCodeFixProvider>(
            source,
            source,
            options: new CodeFixTestOptions { FixAllInDocumentIterations = 0 });
    }
}
