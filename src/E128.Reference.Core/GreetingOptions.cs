namespace E128.Reference.Core;

/// <summary>
///     Configurable limits for greeting input, storage, queries, and request bodies.
/// </summary>
public sealed class GreetingOptions
{
    public static string SectionName => "Greetings";

    public int MaxNameLength { get; set; } = 256;

    public int MaxRetainedGreetings { get; set; } = 10000;

    public int MaxRecentCount { get; set; } = 100;

    public int DefaultRecentCount { get; set; } = 10;

    /// <summary>
    ///     Maximum request body length in bytes.
    /// </summary>
    public long MaxRequestBodyLength { get; set; } = 16384;

    /// <summary>
    ///     Gets whether <see cref="MaxNameLength" /> is positive. The service constructor and the options
    ///     registration both enforce this rule.
    /// </summary>
    /// <returns><see langword="true" /> when the value is valid.</returns>
    public bool HasValidMaxNameLength()
    {
        return MaxNameLength > 0;
    }

    /// <summary>
    ///     Gets whether <see cref="MaxRetainedGreetings" /> is positive. The repository constructor and the
    ///     options registration both enforce this rule.
    /// </summary>
    /// <returns><see langword="true" /> when the value is valid.</returns>
    public bool HasValidMaxRetainedGreetings()
    {
        return MaxRetainedGreetings > 0;
    }

    /// <summary>
    ///     Gets whether <see cref="MaxRecentCount" /> is positive.
    /// </summary>
    /// <returns><see langword="true" /> when the value is valid.</returns>
    public bool HasValidMaxRecentCount()
    {
        return MaxRecentCount > 0;
    }

    /// <summary>
    ///     Gets whether <see cref="DefaultRecentCount" /> is positive and at most <see cref="MaxRecentCount" />.
    /// </summary>
    /// <returns><see langword="true" /> when the value is valid.</returns>
    public bool HasValidDefaultRecentCount()
    {
        return DefaultRecentCount > 0 && DefaultRecentCount <= MaxRecentCount;
    }

    /// <summary>
    ///     Gets whether <see cref="MaxRequestBodyLength" /> is positive.
    /// </summary>
    /// <returns><see langword="true" /> when the value is valid.</returns>
    public bool HasValidMaxRequestBodyLength()
    {
        return MaxRequestBodyLength > 0;
    }
}
