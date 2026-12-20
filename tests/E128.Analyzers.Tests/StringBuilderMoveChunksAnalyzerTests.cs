using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class StringBuilderMoveChunksAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<StringBuilderMoveChunksAnalyzer>(
            "using System.Text;\n\n" + code);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task ReportsSnapshotThenClear()
    {
        return VerifyAsync("""
                           class C
                           {
                               StringBuilder M(StringBuilder source)
                               {
                                   {|E128415:var snapshot = new StringBuilder(source.ToString());|}
                                   source.Clear();
                                   return snapshot;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SkipsSnapshotWhenAnotherTypeReceivesTheString()
    {
        return VerifyAsync("""
                           sealed class Wrapper
                           {
                               public Wrapper(string value)
                               {
                               }
                           }

                           class C
                           {
                               void M(StringBuilder source)
                               {
                                   var snapshot = new Wrapper(source.ToString());
                                   source.Clear();
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task SkipsSnapshotWhenSourceStaysInUse()
    {
        return VerifyAsync("""
                           class C
                           {
                               void M(StringBuilder source)
                               {
                                   var snapshot = new StringBuilder(source.ToString());
                                   source.Append("x");
                                   source.Clear();
                               }
                           }
                           """);
    }
}
