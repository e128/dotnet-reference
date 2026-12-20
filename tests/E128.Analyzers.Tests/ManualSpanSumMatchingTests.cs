using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ManualSpanSumMatchingTests
{
    private static ForEachStatementSyntax Loop(string body)
    {
        var statement = SyntaxFactory.ParseStatement("foreach (var value in values) " + body);
        return Assert.IsType<ForEachStatementSyntax>(statement);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("{ sum += value; }", 0, "sum")]
    [InlineData("sum += value;", 0, "sum")]
    [InlineData("{ if (value > max) max = value; }", 1, "max")]
    [InlineData("{ if (value < min) { min = value; } }", 2, "min")]
    [InlineData("{ avg += value / values.Length; }", 3, "avg")]
    public void TryMatchLoop_MatchesSupportedReductions(
        string body,
        int expectedOperation,
        string expectedAccumulator)
    {
        var loop = Loop(body);

        Assert.True(ManualSpanSumAnalyzer.TryMatchLoop(loop, out var operation, out var accumulatorName));
        Assert.Equal((SpanOperation)expectedOperation, operation);
        Assert.Equal(expectedAccumulator, accumulatorName);
    }

    [Theory]
    [Trait("Category", "CI")]
    [InlineData("{ Sum(); }")]
    [InlineData("{ sum = value; }")]
    [InlineData("{ sum *= value; }")]
    [InlineData("{ sum += 1; }")]
    [InlineData("{ values[0] += value; }")]
    [InlineData("{ sum += other; }")]
    [InlineData("{ sum += value + 1; }")]
    [InlineData("{ avg += value * values.Length; }")]
    [InlineData("{ avg += other / values.Length; }")]
    [InlineData("{ avg += value / other.Length; }")]
    [InlineData("{ avg += value / count; }")]
    [InlineData("{ avg += value / values.Count; }")]
    [InlineData("{ if (value > max) { max = value; } else { max = 0; } }")]
    [InlineData("{ if (value) { max = value; } }")]
    [InlineData("{ if (value + 0 > max) { max = value; } }")]
    [InlineData("{ if (other > max) { max = value; } }")]
    [InlineData("{ if (value > 0) { max = value; } }")]
    [InlineData("{ if (value >= max) { max = value; } }")]
    [InlineData("{ if (value > max) return; }")]
    [InlineData("{ if (value > max) { max++; } }")]
    [InlineData("{ if (value > max) { } }")]
    [InlineData("{ if (value > max) { holder.max = value; } }")]
    [InlineData("{ if (value > max) { max = Some(value); } }")]
    [InlineData("{ if (value > max) { other = value; } }")]
    [InlineData("{ if (value > max) { max = other; } }")]
    [InlineData("{ if (value > max) max += value; }")]
    [InlineData("{ if (value < min) min -= value; }")]
    [InlineData("{ sum += value; sum += value; }")]
    [InlineData("{ }")]
    public void TryMatchLoop_RejectsOtherLoopBodies(string body)
    {
        var loop = Loop(body);

        Assert.False(ManualSpanSumAnalyzer.TryMatchLoop(loop, out var operation, out var accumulatorName));
        Assert.Equal(SpanOperation.Sum, operation);
        Assert.Equal(string.Empty, accumulatorName);
    }
}
