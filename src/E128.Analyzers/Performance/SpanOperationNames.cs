namespace E128.Analyzers.Performance;

/// <summary>
///     Maps a <see cref="SpanOperation" /> to the TensorPrimitives member name shared by the
///     analyzer message and the fix provider output.
/// </summary>
internal static class SpanOperationNames
{
    internal static string TensorPrimitivesMember(SpanOperation operation)
    {
        return operation switch
        {
            SpanOperation.Max => "Max",
            SpanOperation.Min => "Min",
            SpanOperation.Average => "Average",
            SpanOperation.StdDev => "StdDev",
            SpanOperation.Sum => "Sum",
            _ => "Sum"
        };
    }
}
