using System;
using System.Threading.Tasks;
using E128.Analyzers.Performance;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class StringBuilderPoolAnalyzerBranchCoverageTests
{
    private const string PoolType = """
                                    namespace Example.Core.Text
                                    {
                                        public abstract class StringBuilderPool
                                        {
                                            public static StringBuilderPool Shared => null;
                                            public abstract System.Text.StringBuilder Rent();
                                            public abstract void Return(System.Text.StringBuilder builder);
                                        }
                                    }
                                    """;

    private static Task VerifyWithPoolAsync(
        string code,
        AnalyzerTestOptions? options = null)
    {
        return AnalyzerTestRunner.VerifyAsync<StringBuilderPoolAnalyzer>(code + PoolType, options: options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new StringBuilderPoolAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenImplicitCreationTargetsAnotherType()
    {
        return VerifyWithPoolAsync("""
                                   using System.Collections.Generic;
                                   class C
                                   {
                                       void M()
                                       {
                                           List<int> list = new();
                                           object o = new();
                                           _ = list;
                                           _ = o;
                                       }
                                   }
                                   """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenImplicitCreationHasNoTargetType()
    {
        return VerifyWithPoolAsync("""
                                   class C
                                   {
                                       void M()
                                       {
                                           var x = new();
                                       }
                                   }
                                   """,
            new AnalyzerTestOptions { CompilerDiagnostics = CompilerDiagnostics.None });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenCreatingAnUnresolvedType()
    {
        return VerifyWithPoolAsync("""
                                   class C
                                   {
                                       void M()
                                       {
                                           _ = new Missing();
                                       }
                                   }
                                   """,
            new AnalyzerTestOptions { CompilerDiagnostics = CompilerDiagnostics.None });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenAnotherClassIsNamedLikeThePoolOnlyByPrefix()
    {
        return VerifyWithPoolAsync("""
                                   using System.Text;
                                   class StringBuilderPoolHelper
                                   {
                                       void M()
                                       {
                                           var sb = {|E128081:new StringBuilder()|};
                                           _ = sb;
                                       }
                                   }
                                   """);
    }
}
