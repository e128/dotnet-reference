using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class RuntimeHashCodeBoundaryAnalyzerTests
{
    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAGeneralValueHashEscapesEquality()
    {
        return AnalyzerTestRunner.VerifyAsync<RuntimeHashCodeBoundaryAnalyzer>("""
                           class C
                           {
                               int M(int value)
                               {
                                   return {|E128335:value.GetHashCode()|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheHashBelongsToAnEqualityOverride()
    {
        return AnalyzerTestRunner.VerifyAsync<RuntimeHashCodeBoundaryAnalyzer>("""
                           class C
                           {
                               private readonly int _value;

                               public override int GetHashCode()
                               {
                                   return _value.GetHashCode();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheReceiverIsAString()
    {
        return AnalyzerTestRunner.VerifyAsync<RuntimeHashCodeBoundaryAnalyzer>("""
                           class C
                           {
                               int M(string value)
                               {
                                   return value.GetHashCode();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheHashBelongsToAnEqualsOverride()
    {
        return AnalyzerTestRunner.VerifyAsync<RuntimeHashCodeBoundaryAnalyzer>("""
                           class C
                           {
                               private readonly int _value;

                               public override bool Equals(object? other)
                               {
                                   return _value.GetHashCode() == 0;
                               }
                           }
                           """);
    }
}
