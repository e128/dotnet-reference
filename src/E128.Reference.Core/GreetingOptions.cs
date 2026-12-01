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
}
