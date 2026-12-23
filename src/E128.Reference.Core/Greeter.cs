using System;
using E128.Reference.Core.Models;

namespace E128.Reference.Core;

/// <summary>
///     Formats greeting messages. It owns the default recipient name, the rule that a null name
///     means the default, and the greeting template.
/// </summary>
public sealed class Greeter
{
    /// <summary>
    ///     The one owner of the default greeting name. Every caller reads this property.
    /// </summary>
    public static string DefaultGreetingName => "World";

    private readonly string _defaultName;
    private readonly string _defaultGreeting;

    public Greeter()
        : this(DefaultGreetingName)
    {
    }

    public Greeter(string defaultName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(defaultName);
        _defaultName = defaultName;
        _defaultGreeting = Format(defaultName);
    }

    public string Greet()
    {
        return _defaultGreeting;
    }

    public string Greet(string? name)
    {
        if (name is null)
        {
            return _defaultGreeting;
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return Format(name);
    }

    internal Greeting Create(string? name, DateTimeOffset createdAt)
    {
        return new Greeting(Greet(name), name ?? _defaultName, createdAt);
    }

    private static string Format(string name)
    {
        return $"Hello, {name}!";
    }
}
