using System;
using System.IO;
using System.Threading.Tasks;
using Xunit;

namespace E128.Reference.Cli.Tests;

public sealed class CliAppTests
{
    [Theory]
    [Trait("Category", "CI")]
    [InlineData("World", 0)]
    [InlineData(" ", 1)]
    public async Task Main_ReturnsExitCodeForGreetingOutcome(string name, int expectedExitCode)
    {
        var exitCode = await Program.Main(["--name", name]);

        Assert.Equal(expectedExitCode, exitCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void MapResult_WithNull_ReturnsUnknownResultExitCode()
    {
        var configuration = CliApp.CreateRootCommand().Parse([]).InvocationConfiguration;

        var (writer, text, exitCode) = CliApp.MapResult(null, configuration);

        Assert.Same(configuration.Error, writer);
        Assert.Equal("Unknown greeting result.", text);
        Assert.Equal(2, exitCode);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData(null, null, "Hello, World!")]
    [InlineData("--name", "Claude", "Hello, Claude!")]
    [InlineData("-n", "World", "Hello, World!")]
    public async Task Invoke_WithValidArguments_WritesGreetingAndExitsZero(string? option, string? name, string expectedGreeting)
    {
        string[] args = option is null || name is null ? [] : [option, name];

        var (exitCode, output, error) = await InvokeAsync(args);

        Assert.Equal(0, exitCode);
        Assert.Equal(expectedGreeting, output.TrimEnd());
        Assert.Equal(string.Empty, error);
    }

    /// <summary>
    ///     A blank name is the expected failure case of the result union, so the command reports
    ///     that case through its own exit code and writes the reason to standard error.
    /// </summary>
    [Fact]
    [Trait("Category", "CI")]
    public async Task Invoke_WithBlankName_ReturnsExpectedFailureExitCode()
    {
        var (exitCode, output, error) = await InvokeAsync(["--name", " "]);

        Assert.Equal(1, exitCode);
        Assert.Equal("A recipient name cannot be blank.", error.TrimEnd());
        Assert.Equal(string.Empty, output);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Invoke_WithHelpOption_ListsNameOptionAndAliasWithoutGreeting()
    {
        var (exitCode, output, error) = await InvokeAsync(["--help"]);

        Assert.Equal(0, exitCode);
        Assert.Contains("--name", output, StringComparison.Ordinal);
        Assert.Contains("-n", output, StringComparison.Ordinal);
        Assert.Contains("The name to greet", output, StringComparison.Ordinal);
        Assert.DoesNotContain("Hello,", output, StringComparison.Ordinal);
        Assert.Equal(string.Empty, error);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Invoke_WithUnknownOption_ReportsParseErrorWithoutGreeting()
    {
        var (exitCode, output, error) = await InvokeAsync(["--unknown"]);

        Assert.NotEqual(0, exitCode);
        Assert.Contains("--unknown", error, StringComparison.Ordinal);
        Assert.DoesNotContain("Hello,", output, StringComparison.Ordinal);
    }

    private static async Task<(int ExitCode, string Output, string Error)> InvokeAsync(string[] args)
    {
        await using var output = new StringWriter();
        await using var error = new StringWriter();
        var parseResult = CliApp.CreateRootCommand().Parse(args);
        parseResult.InvocationConfiguration.Output = output;
        parseResult.InvocationConfiguration.Error = error;

        var exitCode = await parseResult.InvokeAsync(cancellationToken: TestContext.Current.CancellationToken);

        return (exitCode, output.ToString(), error.ToString());
    }
}
