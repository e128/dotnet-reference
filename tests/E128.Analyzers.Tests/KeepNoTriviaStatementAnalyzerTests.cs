using System.Threading.Tasks;
using E128.Analyzers.Reliability;
using Xunit;

namespace E128.Analyzers.Tests;

public sealed class KeepNoTriviaStatementAnalyzerTests
{
    private static Task VerifyAsync(string code)
    {
        return AnalyzerTestRunner.VerifyAsync<KeepNoTriviaStatementAnalyzer>(
            code,
            options: new AnalyzerTestOptions { AdditionalReferences = RoslynApiReferences.All });
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_RemoveNodeOfStatement()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.CSharp.Syntax;

                           class C
                           {
                               static void Run(SyntaxNode root, ExpressionStatementSyntax statement)
                               {
                                   root.RemoveNode(statement, {|E128378:SyntaxRemoveOptions.KeepNoTrivia|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_RemoveNodeOfMemberDeclaration()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.CSharp.Syntax;

                           class C
                           {
                               static void Run(SyntaxNode root, MethodDeclarationSyntax method)
                               {
                                   root.RemoveNode(method, {|E128378:SyntaxRemoveOptions.KeepNoTrivia|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_RemoveNodeOnSyntaxEditor()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.CSharp.Syntax;

                           internal sealed class SyntaxEditor
                           {
                               internal void RemoveNode(SyntaxNode node, SyntaxRemoveOptions options)
                               {
                               }
                           }

                           class C
                           {
                               static void Run(SyntaxEditor editor, ExpressionStatementSyntax statement)
                               {
                                   editor.RemoveNode(statement, {|E128378:SyntaxRemoveOptions.KeepNoTrivia|});
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task Reports_RemoveNodesOfStatements()
    {
        return VerifyAsync("""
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
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_KeepUnbalancedDirectives()
    {
        return VerifyAsync("""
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
    public Task NoReport_RemovalOfAttribute()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.CSharp.Syntax;

                           class C
                           {
                               static void Run(SyntaxNode root, AttributeSyntax attribute)
                               {
                                   root.RemoveNode(attribute, SyntaxRemoveOptions.KeepNoTrivia);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_OptionsValueFromVariable()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.CSharp.Syntax;

                           class C
                           {
                               static void Run(SyntaxNode root, ExpressionStatementSyntax statement, SyntaxRemoveOptions options)
                               {
                                   root.RemoveNode(statement, options);
                               }
                           }
                           """);
    }

    [Fact]
    [Trait("Category", "CI")]
    public Task NoReport_RemovalOfExpression()
    {
        return VerifyAsync("""
                           using Microsoft.CodeAnalysis;
                           using Microsoft.CodeAnalysis.CSharp.Syntax;

                           class C
                           {
                               static void Run(SyntaxNode root, ExpressionSyntax expression)
                               {
                                   root.RemoveNode(expression, SyntaxRemoveOptions.KeepNoTrivia);
                               }
                           }
                           """);
    }
}
