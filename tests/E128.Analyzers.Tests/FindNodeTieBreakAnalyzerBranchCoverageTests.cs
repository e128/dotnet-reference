using System;
using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class FindNodeTieBreakAnalyzerBranchCoverageTests
{
    private const string Usings = """
                                  using System;
                                  using Microsoft.CodeAnalysis;
                                  using Microsoft.CodeAnalysis.CSharp.Syntax;
                                  using Microsoft.CodeAnalysis.Text;

                                  """;

    private static Task VerifyAsync(string code, AnalyzerTestOptions? options = null)
    {
        return AnalyzerTestRunner.VerifyAsync<FindNodeTieBreakAnalyzer>(
            Usings + code,
            options: (options ?? new AnalyzerTestOptions()) with { AdditionalReferences = RoslynApiReferences.All });
    }

    [Fact]
    [Trait("Category", "CI")]
    public void Initialize_NullContext_Throws()
    {
        var analyzer = new FindNodeTieBreakAnalyzer();

        _ = Assert.Throws<ArgumentNullException>(() => analyzer.Initialize(null!));
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_FindNodeTestedWithAnIsTypeExpression()
    {
        return VerifyAsync("""
                           class C
                           {
                               static bool Test(SyntaxNode root, TextSpan span)
                               {
                                   return {|E128423:root.FindNode(span)|} is InvocationExpressionSyntax;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_FindNodeCastToInvocation()
    {
        return VerifyAsync("""
                           class C
                           {
                               static InvocationExpressionSyntax Get(SyntaxNode root, TextSpan span)
                               {
                                   return (InvocationExpressionSyntax){|E128423:root.FindNode(span)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_FindNodeInParenthesesTestedAsInvocation()
    {
        return VerifyAsync("""
                           class C
                           {
                               static bool Test(SyntaxNode root, TextSpan span)
                               {
                                   return ({|E128423:root.FindNode(span)|}) is InvocationExpressionSyntax;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_FindNodeMatchedByAParenthesizedDeclarationPattern()
    {
        return VerifyAsync("""
                           class C
                           {
                               static InvocationExpressionSyntax? Get(SyntaxNode root, TextSpan span)
                               {
                                   return {|E128423:root.FindNode(span)|} is (InvocationExpressionSyntax invocation) ? invocation : null;
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_FindNodeMatchedByNegatedOrParenthesizedTypePatterns()
    {
        return VerifyAsync("""
                           class C
                           {
                               static bool Test(SyntaxNode root, TextSpan span)
                               {
                                   return {|E128423:root.FindNode(span)|} is not InvocationExpressionSyntax
                                       || {|E128423:root.FindNode(span)|} is (InvocationExpressionSyntax);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenFindNodeIsComparedOrMatchedWithANonTypePattern()
    {
        return VerifyAsync("""
                           class C
                           {
                               static bool Compare(SyntaxNode root, SyntaxNode other, TextSpan span)
                               {
                                   return root.FindNode(span) == null
                                          || null == root.FindNode(span)
                                          || other == root.FindNode(span)
                                          || root.FindNode(span) == other;
                               }

                               static bool Patterns(SyntaxNode root, TextSpan span)
                               {
                                   return root.FindNode(span) is null || root.FindNode(span) is { };
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenTheLocalHoldingFindNodeIsDeclaredOutsideAnyBlock()
    {
        return VerifyAsync(
            "SyntaxNode root = null!;\nTextSpan span = default;\nvar node = root.FindNode(span);\n_ = node;",
            new AnalyzerTestOptions { OutputKind = OutputKind.ConsoleApplication });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_RegisterNodeFixThroughAMemberAccess()
    {
        return VerifyAsync("""
                           public class Base
                           {
                               public static void RegisterNodeFix<TNode>(int context, string key, Action<TNode> fix)
                               {
                               }
                           }

                           class C
                           {
                               static void Register(int context)
                               {
                                   {|E128423:Base.RegisterNodeFix<InvocationExpressionSyntax>(context, "key", static invocation => _ = invocation)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRegisterNodeFixHasNoExplicitTypeArgument()
    {
        return VerifyAsync("""
                           public class Base
                           {
                               public static void RegisterNodeFix<TNode>(int context, string key, Action<TNode> fix)
                               {
                               }

                               protected static void Own<TNode>(int context, Action<TNode> fix)
                               {
                                   RegisterNodeFix(context, "key", fix);
                               }
                           }

                           class C
                           {
                               static void Register(int context)
                               {
                                   Base.RegisterNodeFix(context, "key", (InvocationExpressionSyntax invocation) => _ = invocation);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Silent_WhenRegisterNodeFixTargetsAnotherNodeType()
    {
        return VerifyAsync("""
                           public class Base
                           {
                               public static void RegisterNodeFix<TNode>(int context, string key, Action<TNode> fix)
                               {
                               }

                               public static void RegisterNodeFix<TNode, TOther>(int context, string key, Action<TNode> fix)
                               {
                               }
                           }

                           class C
                           {
                               static void Register(int context)
                               {
                                   Base.RegisterNodeFix<StatementSyntax>(context, "key", static statement => _ = statement);
                                   Base.RegisterNodeFix<InvocationExpressionSyntax, int>(context, "key", static invocation => _ = invocation);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_RegisterNodeFixWhenExtraArgumentsLandInAParamsArray()
    {
        return VerifyAsync("""
                           public class Base
                           {
                               public static void RegisterNodeFix<TNode>(int context, string key, Action<TNode> fix, params int[] flags)
                               {
                               }
                           }

                           class C
                           {
                               static void Register(int context)
                               {
                                   {|E128423:Base.RegisterNodeFix<InvocationExpressionSyntax>(context, "key", static invocation => _ = invocation, 1, 2)|};
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_RegisterNodeFixWhenTheTieBreakIsANullConstant()
    {
        return VerifyAsync("""
                           public class Base
                           {
                               public static void RegisterNodeFix<TNode>(int context, string key, Action<TNode> fix, bool? getInnermostNodeForTie)
                               {
                               }
                           }

                           class C
                           {
                               static void Register(int context)
                               {
                                   {|E128423:Base.RegisterNodeFix<InvocationExpressionSyntax>(context, "key", static invocation => _ = invocation, getInnermostNodeForTie: null)|};
                               }
                           }
                           """);
    }
}
