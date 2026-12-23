namespace CloneScan;

/// <summary>
///     One method body that reaches the token threshold. <see cref="Hash" /> keys its normalized
///     token stream, and <see cref="Location" /> names it in a report.
/// </summary>
internal sealed record CloneMember(string Hash, string Location);
