using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class SpanOperationNamesTests
{
    [Theory]
    [Trait("Category", "CI")]
    [InlineData(1, "Max")]
    [InlineData(2, "Min")]
    [InlineData(3, "Average")]
    [InlineData(4, "StdDev")]
    [InlineData(0, "Sum")]
    [InlineData(99, "Sum")]
    public void TensorPrimitivesMember_MapsOperationToMemberName(int operation, string expected)
    {
        Assert.Equal(expected, SpanOperationNames.TensorPrimitivesMember((SpanOperation)operation));
    }
}
