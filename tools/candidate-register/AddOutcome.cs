namespace CandidateRegister;

internal sealed record AddOutcome(
    string Status,
    string File,
    int Line,
    string Section,
    string Pattern,
    string Detail);
