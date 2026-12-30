using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class StringBuilderPoolCodeFixProviderBranchCoverageGapTests
{
    private const string Pool = """
                                namespace Example.Core.Text
                                {
                                    public abstract class StringBuilderPool
                                    {
                                        public static StringBuilderPool Shared => null;
                                        public abstract System.Text.StringBuilder Rent();
                                        public abstract System.Text.StringBuilder Rent(int capacity);
                                        public abstract void Return(System.Text.StringBuilder builder);
                                    }
                                }
                                """;

    private static string Source(string body)
    {
        return "using System.Text;\n" + Pool + "\nclass C\n{\n    void M()\n    {\n" + body + "\n    }\n}\n";
    }

    private static Task VerifyNoFixAsync(string body)
    {
        return CodeFixTestRunner.NoFixAsync<StringBuilderPoolAnalyzer, StringBuilderPoolCodeFixProvider>(Source(body));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheTargetTypedCreationWouldIntroduceAnUnpairedRent()
    {
        return VerifyNoFixAsync("        StringBuilder sb = {|E128081:new()|};\n        _ = sb.Append('a');");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheTargetTypedCreationSpecifiesCapacity()
    {
        return VerifyNoFixAsync("        StringBuilder sb = {|E128081:new(64)|};\n        _ = sb.Append('a');");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheInitializerSetsCapacity()
    {
        return VerifyNoFixAsync("        var sb = {|E128081:new StringBuilder { Capacity = 64 }|};\n        _ = sb.Append('a');");
    }

    [Theory]
    [InlineData("var sb = {|E128081:new StringBuilder(++capacity)|};")]
    [InlineData("StringBuilder sb = {|E128081:new(++capacity)|};")]
    [InlineData("var sb = {|E128081:new StringBuilder { Capacity = ++capacity }|};")]
    [Trait("Category", "CI")]
    public Task NoFix_WhenConstructionHasASideEffect(string declaration)
    {
        return VerifyNoFixAsync(
            $"        int capacity = 32;\n        {declaration}\n        _ = sb.Append(capacity);");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenADelegateCapturesTheBuilder()
    {
        return VerifyNoFixAsync(
            "        var sb = {|E128081:new StringBuilder()|};\n        System.Action append = () => sb.Append('a');\n        _ = append;");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheCreationCarriesASeedString()
    {
        return VerifyNoFixAsync(
            "        var sb = {|E128081:new StringBuilder(\"seed\")|};\n        _ = sb.Append('a');");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheCreationCarriesTwoArguments()
    {
        return VerifyNoFixAsync(
            "        var sb = {|E128081:new StringBuilder(16, 1024)|};\n        _ = sb.Append('a');");
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheTargetTypedCreationCarriesASeedString()
    {
        return VerifyNoFixAsync(
            "        StringBuilder sb = {|E128081:new(\"seed\")|};\n        _ = sb.Append('a');");
    }
}
