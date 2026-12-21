using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class FindNodeTieBreakAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<FindNodeTieBreakAnalyzer>(
            code,
            options: new AnalyzerTestOptions { AdditionalReferences = RoslynApiReferences.All });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_FindNodePatternMatchedAsInvocation()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.CSharp.Syntax;
                           using Microsoft.CodeAnalysis.Text;

                           class C
                           {
                               static void Fix(SyntaxNode root, TextSpan span)
                               {
                                   if ({|E128423:root.FindNode(span)|} is not InvocationExpressionSyntax invocation)
                                   {
                                       return;
                                   }

                                   _ = invocation;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_FindNodeAssignedToLocalThenPatternMatched()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.CSharp.Syntax;
                           using Microsoft.CodeAnalysis.Text;

                           class C
                           {
                               static void Fix(SyntaxNode root, TextSpan span)
                               {
                                   var node = {|E128423:root.FindNode(span)|};
                                   if (node is not InvocationExpressionSyntax invocation)
                                   {
                                       return;
                                   }

                                   _ = invocation;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_FindNodeCastWithAsExpression()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.CSharp.Syntax;
                           using Microsoft.CodeAnalysis.Text;

                           class C
                           {
                               static InvocationExpressionSyntax? Get(SyntaxNode root, TextSpan span)
                               {
                                   return {|E128423:root.FindNode(span)|} as InvocationExpressionSyntax;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_FindNodeWithFalseTieBreakFlag()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.CSharp.Syntax;
                           using Microsoft.CodeAnalysis.Text;

                           class C
                           {
                               static bool IsInvocation(SyntaxNode root, TextSpan span)
                               {
                                   return {|E128423:root.FindNode(span, getInnermostNodeForTie: false)|} is InvocationExpressionSyntax;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_FindNodeWithNonConstantTieBreakFlag()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.CSharp.Syntax;
                           using Microsoft.CodeAnalysis.Text;

                           class C
                           {
                               static bool IsInvocation(SyntaxNode root, TextSpan span, bool useInnermost)
                               {
                                   return {|E128423:root.FindNode(span, getInnermostNodeForTie: useInnermost)|} is InvocationExpressionSyntax;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenTieBreakIsTrue()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.CSharp.Syntax;
                           using Microsoft.CodeAnalysis.Text;

                           class C
                           {
                               static void Fix(SyntaxNode root, TextSpan span)
                               {
                                   if (root.FindNode(span, getInnermostNodeForTie: true) is not InvocationExpressionSyntax invocation)
                                   {
                                       return;
                                   }

                                   _ = invocation;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenResultIsNotExpectedAsInvocation()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.CSharp.Syntax;
                           using Microsoft.CodeAnalysis.Text;

                           class C
                           {
                               static bool IsStatement(SyntaxNode root, TextSpan span)
                               {
                                   return root.FindNode(span) is StatementSyntax;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_WhenFindNodeIsOnAnotherType()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis.Text;

                           class Helper
                           {
                               public object FindNode(TextSpan span) => span;
                           }

                           class C
                           {
                               static bool IsInvocation(Helper helper, TextSpan span)
                               {
                                   return helper.FindNode(span) is object;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_RegisterNodeFixInvocationWithoutTieBreak()
    {
        return VerifyAsync("""
                           using System;
                           using Microsoft.CodeAnalysis.CSharp.Syntax;

                           class Base
                           {
                               protected static void RegisterNodeFix<TNode>(int context, string key, Action<TNode> fix)
                               {
                               }

                               protected static void RegisterNodeFix<TNode>(int context, string key, Action<TNode> fix, bool getInnermostNodeForTie)
                               {
                               }
                           }

                           class C : Base
                           {
                               static void Register(int context)
                               {
                                   {|E128423:RegisterNodeFix<InvocationExpressionSyntax>(context, "key", static invocation => _ = invocation)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_RegisterNodeFixInvocationWithTieBreak()
    {
        return VerifyAsync("""
                           using System;
                           using Microsoft.CodeAnalysis.CSharp.Syntax;

                           class Base
                           {
                               protected static void RegisterNodeFix<TNode>(int context, string key, Action<TNode> fix, bool getInnermostNodeForTie)
                               {
                               }
                           }

                           class C : Base
                           {
                               static void Register(int context)
                               {
                                   RegisterNodeFix<InvocationExpressionSyntax>(context, "key", static invocation => _ = invocation, getInnermostNodeForTie: true);
                               }
                           }
                           """);
    }
}
