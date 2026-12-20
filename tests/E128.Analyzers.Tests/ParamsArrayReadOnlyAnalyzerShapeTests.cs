using System;
using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class ParamsArrayReadOnlyAnalyzerShapeTests
{
    private const string ReassignedParameter = """
        class C
        {
            private int M(params int[] values)
            {
                values = new int[1];
                return values.Length;
            }
        }
        """;

    private const string ParameterOnTheRight = """
        class C
        {
            private void M({|E128340:params int[] values|})
            {
                object copy;
                copy = values;
                _ = copy;
            }
        }
        """;


    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheBodyReassignsTheParameter()
    {
        return AnalyzerTestRunner.VerifyAsync<ParamsArrayReadOnlyAnalyzer>(ReassignedParameter);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheParameterIsOnlyTheRightSideOfAnAssignment()
    {
        return AnalyzerTestRunner.VerifyAsync<ParamsArrayReadOnlyAnalyzer>(ParameterOnTheRight);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new ParamsArrayReadOnlyAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }
}
