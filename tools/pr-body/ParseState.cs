namespace PrBody;

internal sealed class ParseState
{
    internal string BaseRef { get; set; } = "origin/main";

    internal string? OutputPath { get; set; }

    internal bool Json { get; set; }

    internal bool SelfTest { get; set; }

    internal bool ShowHelp { get; set; }
}
