using System.Linq;
using E128.Analyzers.Security;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class DevelopmentGuardBranchTests
{
    private static bool ProbeIsGuarded(string source)
    {
        var root = CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)
            .GetRoot(TestContext.Current.CancellationToken);
        var probe = Assert.Single(
            root.DescendantNodes().OfType<IdentifierNameSyntax>(),
            static name => string.Equals(name.Identifier.ValueText, "Probe", System.StringComparison.Ordinal));

        return DevelopmentGuard.IsInside(probe);
    }

    private static bool BodyIsGuarded(string body)
    {
        return ProbeIsGuarded("class C { void M() { " + body + " } }");
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("if (env.IsDevelopment()) { Probe(); }")]
    [InlineData("if ((env.IsDevelopment())) { Probe(); }")]
    [InlineData("if (env.IsEnvironment(\"Development\")) { Probe(); }")]
    [InlineData("if (isDev) { Probe(); }")]
    [InlineData("if (IsDevelopment) { Probe(); }")]
    [InlineData("if (ISDEV) { Probe(); }")]
    [InlineData("if (isDev && other) { Probe(); }")]
    [InlineData("if (other && isDev) { Probe(); }")]
    [InlineData("if (isDev || env.IsDevelopment()) { Probe(); }")]
    [InlineData("if (!env.IsDevelopment()) { } else { Probe(); }")]
    [InlineData("if (!(isDev)) { } else { Probe(); }")]
    [InlineData("if (other) { if (isDev) { Probe(); } }")]
    [InlineData("var x = isDev ? Probe() : 0;")]
    [InlineData("var x = !isDev ? 0 : Probe();")]
    public void Inside_WhenTheBranchOnlyRunsInDevelopment(string body)
    {
        Assert.True(BodyIsGuarded(body));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("Probe();")]
    [InlineData("if (other) { Probe(); }")]
    [InlineData("if (env.IsDevelopment()) { } else { Probe(); }")]
    [InlineData("if (!env.IsDevelopment()) { Probe(); }")]
    [InlineData("if (!other) { } else { Probe(); }")]
    [InlineData("if (~flag) { } else { Probe(); }")]
    [InlineData("if (isDev || other) { Probe(); }")]
    [InlineData("if (other || isDev) { Probe(); }")]
    [InlineData("if (isDev == other) { Probe(); }")]
    [InlineData("if (IsDevelopment()) { Probe(); }")]
    [InlineData("if (env.Check()) { Probe(); }")]
    [InlineData("if (env.IsEnvironment(\"Production\")) { Probe(); }")]
    [InlineData("if (env.IsEnvironment(\"Development\", other)) { Probe(); }")]
    [InlineData("if (env.IsEnvironment(name)) { Probe(); }")]
    [InlineData("if (env.IsEnvironment(1)) { Probe(); }")]
    [InlineData("if (IsEnvironment(\"Development\")) { Probe(); }")]
    [InlineData("var x = other ? Probe() : 0;")]
    [InlineData("var x = other ? 0 : Probe();")]
    [InlineData("var x = isDev ? 0 : Probe();")]
    [InlineData("var x = !isDev ? Probe() : 0;")]
    public void Outside_WhenNoDevelopmentGuardCoversTheNode(string body)
    {
        Assert.False(BodyIsGuarded(body));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("ConfigureDevelopment", true)]
    [InlineData("ConfigureDevelopmentServices", true)]
    [InlineData("ConfigureProduction", false)]
    [InlineData("configuredevelopment", false)]
    public void MethodName_DecidesWhetherTheBodyIsDevelopmentOnly(string name, bool expected)
    {
        Assert.Equal(
            expected,
            ProbeIsGuarded("class C { void " + name + "() { Probe(); } }"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Lambda_InsideADevelopmentMethodIsStillGuarded()
    {
        Assert.True(
            ProbeIsGuarded("class C { void ConfigureDevelopment() { run(() => Probe()); } }"));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Guard_AppliesToTheStatementBranchOnly_NotToTheCondition()
    {
        Assert.False(BodyIsGuarded("if (Probe() && isDev) { }"));
    }
}
