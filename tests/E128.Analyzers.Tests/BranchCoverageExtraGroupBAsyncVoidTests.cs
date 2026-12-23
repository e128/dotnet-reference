using System;
using System.Threading;
using System.Threading.Tasks;
using E128.Analyzers.Design;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class BranchCoverageExtraGroupBAsyncVoidTests
{
    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new AsyncVoidAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public void IsEventHandlerSignature_FalseWhenTheSecondParameterHasNoType()
    {
        var method = SyntaxFactory.MethodDeclaration(
                SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.VoidKeyword)),
                "M")
            .WithParameterList(SyntaxFactory.ParameterList(SyntaxFactory.SeparatedList(
                new[]
                {
                    SyntaxFactory.Parameter(SyntaxFactory.Identifier("sender"))
                        .WithType(SyntaxFactory.ParseTypeName("object")),
                    SyntaxFactory.Parameter(SyntaxFactory.Identifier("e"))
                })));

        Assert.False(AsyncVoidAnalyzer.IsEventHandlerSignature(method, null!, CancellationToken.None));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheSecondParameterIsNotAnEventArgs()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncVoidAnalyzer>("""
                           using System.Threading.Tasks;
                           class C
                           {
                               async void {|E128007:M|}(object sender, int value)
                               {
                                   await Task.Delay(1);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_WhenTheSecondParameterIsAnEventArgsArray()
    {
        return AnalyzerTestRunner.VerifyAsync<AsyncVoidAnalyzer>("""
                           using System;
                           using System.Threading.Tasks;
                           class C
                           {
                               async void {|E128007:M|}(object sender, EventArgs[] values)
                               {
                                   await Task.Delay(1);
                               }
                           }
                           """);
    }
}
