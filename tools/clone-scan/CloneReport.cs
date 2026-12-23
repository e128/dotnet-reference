namespace CloneScan;

/// <summary>
///     The result of one run: the exit code and the text for standard output and standard error.
/// </summary>
internal sealed record CloneReport(int ExitCode, string Output, string Error);
