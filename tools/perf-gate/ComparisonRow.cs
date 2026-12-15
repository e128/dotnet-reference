namespace PerfGate;

internal sealed record ComparisonRow(
    string Name,
    double BaselineMeanNs,
    double CurrentMeanNs,
    double BaselineAllocatedByteSize,
    double CurrentAllocatedByteSize,
    double TimeChangePercent,
    double AllocationChangePercent,
    bool AllocationRegression,
    bool TimeWarning);
