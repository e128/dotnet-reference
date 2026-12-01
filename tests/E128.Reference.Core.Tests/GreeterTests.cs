using System;
using Xunit;

namespace E128.Reference.Core.Tests;

public sealed class GreeterTests
{
    [Fact]
    [Trait("Category", "CI")]
    public void Greet_ReturnsGreeting_WithDefaultName()
    {
        var greeter = new Greeter();

        var result = greeter.Greet();

        Assert.Equal("Hello, World!", result);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Greet_ReturnsPersonalizedGreeting_WithCustomName()
    {
        var greeter = new Greeter();

        var result = greeter.Greet("Claude");

        Assert.Equal("Hello, Claude!", result);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Greet_ReturnsGreeting_WithCustomDefaultName()
    {
        var greeter = new Greeter("Universe");

        var result = greeter.Greet();

        Assert.Equal("Hello, Universe!", result);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("")]
    [InlineData("   ")]
    public void Greet_Throws_WhenNameIsWhiteSpace(string name)
    {
        var greeter = new Greeter();

        _ = Assert.Throws<ArgumentException>(() => greeter.Greet(name));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Constructor_Throws_WhenDefaultNameIsNull()
    {
        _ = Assert.Throws<ArgumentNullException>(static () => new Greeter(null!));
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_Throws_WhenDefaultNameIsWhiteSpace(string defaultName)
    {
        _ = Assert.Throws<ArgumentException>(() => new Greeter(defaultName));
    }
}
