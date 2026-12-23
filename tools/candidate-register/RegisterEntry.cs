namespace CandidateRegister;

internal sealed record RegisterEntry(
    string File,
    int Line,
    string Kind,
    string Status,
    string Pattern,
    string Raw);
