namespace E128.Tools;

internal sealed class ParseState
{
    internal string Root { get; set; } = string.Empty;

    internal string? Timestamp { get; set; }

    internal bool Json { get; set; }

    internal bool Write { get; set; }

    internal bool Check { get; set; }

    internal bool Release { get; set; }

    internal bool ShowHelp { get; set; }

    internal bool SelfTest { get; set; }
}
