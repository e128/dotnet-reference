namespace PerfGate;

internal sealed record BenchmarkResult(
    string Name,
    double MeanNs,
    double StandardDeviationNs,
    double StandardErrorNs,
    int N,
    double AllocatedByteSize);
