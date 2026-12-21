using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class FindNodeTieBreakCodeFixTests
{
    private static readonly CodeFixTestOptions Options =
        CodeFixTestRunner.StrictWarnings with { AdditionalReferences = RoslynApiReferences.All };

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<FindNodeTieBreakAnalyzer, FindNodeTieBreakCodeFixProvider>(
            source,
            fixedCode,
            options: Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AddsTheTieBreakArgumentToFindNode()
    {
        return VerifyFixAsync(
            """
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
            """,
            """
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
    public Task Fix_ReplacesFalseTieBreakArgument()
    {
        return VerifyFixAsync(
            """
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
            """,
            """
            using Microsoft.CodeAnalysis;
            using Microsoft.CodeAnalysis.CSharp.Syntax;
            using Microsoft.CodeAnalysis.Text;

            class C
            {
                static bool IsInvocation(SyntaxNode root, TextSpan span)
                {
                    return root.FindNode(span, getInnermostNodeForTie: true) is InvocationExpressionSyntax;
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_AddsTheTieBreakArgumentToRegisterNodeFix()
    {
        return VerifyFixAsync(
            """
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
            """,
            """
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
                    RegisterNodeFix<InvocationExpressionSyntax>(context, "key", static invocation => _ = invocation, getInnermostNodeForTie: true);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheTieBreakArgumentIsNotConstant()
    {
        return CodeFixTestRunner.NoFixAsync<FindNodeTieBreakAnalyzer, FindNodeTieBreakCodeFixProvider>(
            """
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
            """,
            Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Fix_ReplacesPositionalFalseTieBreakArgument()
    {
        return VerifyFixAsync(
            """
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
                    {|E128423:RegisterNodeFix<InvocationExpressionSyntax>(context, "key", static invocation => _ = invocation, false)|};
                }
            }
            """,
            """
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
                    RegisterNodeFix<InvocationExpressionSyntax>(context, "key", static invocation => _ = invocation, true);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenThePositionalTieBreakArgumentIsNotConstant()
    {
        return CodeFixTestRunner.NoFixAsync<FindNodeTieBreakAnalyzer, FindNodeTieBreakCodeFixProvider>(
            """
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
                static void Register(int context, bool useInnermost)
                {
                    {|E128423:RegisterNodeFix<InvocationExpressionSyntax>(context, "key", static invocation => _ = invocation, useInnermost)|};
                }
            }
            """,
            Options);
    }
}
