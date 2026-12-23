namespace CandidateRegister;

internal sealed class AddParseState
{
    internal bool Json { get; set; }

    internal bool DryRun { get; set; }

    internal bool Force { get; set; }

    internal string Section { get; set; } = string.Empty;

    internal string Pattern { get; set; } = string.Empty;

    internal string Source { get; set; } = string.Empty;

    internal string Score { get; set; } = string.Empty;

    internal string Status { get; set; } = string.Empty;

    internal string Notes { get; set; } = string.Empty;

    internal string Why { get; set; } = string.Empty;

    internal string ClassName { get; set; } = "design";

    internal string Lang { get; set; } = "cs";

    internal string File { get; set; } = "(none)";

    internal string? Root { get; set; }
}
