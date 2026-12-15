using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class KeepNoTriviaStatementCodeFixTests
{
    private static readonly CodeFixTestOptions Options = new()
    {
        AdditionalReferences = RoslynApiReferences.All,
        CompilerDiagnostics = CodeFixTestRunner.StrictWarnings.CompilerDiagnostics,
        ResidualDiagnosticIds = CodeFixTestRunner.StrictWarnings.ResidualDiagnosticIds,
    };

    private static Task VerifyFixAsync(string source, string fixedCode)
    {
        return CodeFixTestRunner.RunAsync<KeepNoTriviaStatementAnalyzer, KeepNoTriviaStatementCodeFixProvider>(
            source,
            fixedCode,
            options: Options);
    }

    private static Task VerifyNoFixAsync(string code)
    {
        return CodeFixTestRunner.NoFixAsync<KeepNoTriviaStatementAnalyzer, KeepNoTriviaStatementCodeFixProvider>(
            code,
            Options);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesTheOptionForARemovedStatement()
    {
        return VerifyFixAsync(
            """
            using Microsoft.CodeAnalysis;
            using Microsoft.CodeAnalysis.CSharp.Syntax;

            class C
            {
                static void Run(SyntaxNode root, ExpressionStatementSyntax statement)
                {
                    root.RemoveNode(statement, {|E128378:SyntaxRemoveOptions.KeepNoTrivia|});
                }
            }
            """,
            """
            using Microsoft.CodeAnalysis;
            using Microsoft.CodeAnalysis.CSharp.Syntax;

            class C
            {
                static void Run(SyntaxNode root, ExpressionStatementSyntax statement)
                {
                    root.RemoveNode(statement, SyntaxRemoveOptions.KeepUnbalancedDirectives);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_ReplacesTheOptionOnRemoveNodes()
    {
        return VerifyFixAsync(
            """
            using System.Collections.Generic;
            using Microsoft.CodeAnalysis;
            using Microsoft.CodeAnalysis.CSharp.Syntax;

            class C
            {
                static void Run(SyntaxNode root, List<StatementSyntax> statements)
                {
                    root.RemoveNodes(statements, {|E128378:SyntaxRemoveOptions.KeepNoTrivia|});
                }
            }
            """,
            """
            using System.Collections.Generic;
            using Microsoft.CodeAnalysis;
            using Microsoft.CodeAnalysis.CSharp.Syntax;

            class C
            {
                static void Run(SyntaxNode root, List<StatementSyntax> statements)
                {
                    root.RemoveNodes(statements, SyntaxRemoveOptions.KeepUnbalancedDirectives);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task CodeFix_KeepsTheQualifierOfAQualifiedOption()
    {
        return VerifyFixAsync(
            """
            using Microsoft.CodeAnalysis.CSharp.Syntax;

            class C
            {
                static void Run(Microsoft.CodeAnalysis.SyntaxNode root, MethodDeclarationSyntax method)
                {
                    Microsoft.CodeAnalysis.SyntaxNodeExtensions.RemoveNode(root, method, {|E128378:Microsoft.CodeAnalysis.SyntaxRemoveOptions.KeepNoTrivia|});
                }
            }
            """,
            """
            using Microsoft.CodeAnalysis.CSharp.Syntax;

            class C
            {
                static void Run(Microsoft.CodeAnalysis.SyntaxNode root, MethodDeclarationSyntax method)
                {
                    Microsoft.CodeAnalysis.SyntaxNodeExtensions.RemoveNode(root, method, Microsoft.CodeAnalysis.SyntaxRemoveOptions.KeepUnbalancedDirectives);
                }
            }
            """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoFix_WhenTheTypeIsAnAlias()
    {
        return VerifyNoFixAsync("""
                                using Microsoft.CodeAnalysis;
                                using Microsoft.CodeAnalysis.CSharp.Syntax;
                                using RemoveOptions = Microsoft.CodeAnalysis.SyntaxRemoveOptions;

                                class C
                                {
                                    static void Run(SyntaxNode root, ExpressionStatementSyntax statement)
                                    {
                                        root.RemoveNode(statement, {|E128378:RemoveOptions.KeepNoTrivia|});
                                    }
                                }
                                """);
    }
}
