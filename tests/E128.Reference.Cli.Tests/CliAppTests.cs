using System.IO;
using System.Threading.Tasks;
using Xunit;

namespace E128.Reference.Cli.Tests;

public sealed class CliAppTests
{
    [Fact]
    [Trait("Category", "CI")]
    public async Task Main_WithName_ReturnsSuccess()
    {
        var exitCode = await Program.Main(["--name", "World"]);

        Assert.Equal(0, exitCode);
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Main_WithBlankName_ReturnsExpectedFailureExitCode()
    {
        var exitCode = await Program.Main(["--name", " "]);

        Assert.Equal(1, exitCode);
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

    [Fact]
    [Trait("Category", "CI")]
    public async Task Invoke_WithNoArgs_WritesHelloWorld()
    {
        await using var output = new StringWriter();
        var parseResult = CliApp.CreateRootCommand().Parse([]);
        parseResult.InvocationConfiguration.Output = output;

        var exitCode = await parseResult.InvokeAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(0, exitCode);
        Assert.Equal("Hello, World!", output.ToString().TrimEnd());
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Invoke_WithNameOption_WritesPersonalizedGreeting()
    {
        await using var output = new StringWriter();
        var parseResult = CliApp.CreateRootCommand().Parse(["--name", "Claude"]);
        parseResult.InvocationConfiguration.Output = output;

        var exitCode = await parseResult.InvokeAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(0, exitCode);
        Assert.Equal("Hello, Claude!", output.ToString().TrimEnd());
    }

    [Fact]
    [Trait("Category", "CI")]
    public async Task Invoke_WithShortAlias_WritesPersonalizedGreeting()
    {
        await using var output = new StringWriter();
        var parseResult = CliApp.CreateRootCommand().Parse(["-n", "World"]);
        parseResult.InvocationConfiguration.Output = output;

        var exitCode = await parseResult.InvokeAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(0, exitCode);
        Assert.Equal("Hello, World!", output.ToString().TrimEnd());
    }

    /// <summary>
    ///     A blank name is the expected failure case of the result union, so the command reports
    ///     that case through its own exit code and writes the reason to standard error.
    /// </summary>
    [Fact]
    [Trait("Category", "CI")]
    public async Task Invoke_WithBlankName_ReturnsExpectedFailureExitCode()
    {
        await using var output = new StringWriter();
        await using var error = new StringWriter();
        var parseResult = CliApp.CreateRootCommand().Parse(["--name", " "]);
        parseResult.InvocationConfiguration.Output = output;
        parseResult.InvocationConfiguration.Error = error;

        var exitCode = await parseResult.InvokeAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(1, exitCode);
        Assert.Equal("A recipient name cannot be blank.", error.ToString().TrimEnd());
        Assert.Equal(string.Empty, output.ToString());
    }
}
