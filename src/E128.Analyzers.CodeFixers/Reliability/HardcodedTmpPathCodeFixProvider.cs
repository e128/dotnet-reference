using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(HardcodedTmpPathCodeFixProvider))]
[Shared]
public sealed class HardcodedTmpPathCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [HardcodedTmpPathAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        foreach (var diagnostic in context.Diagnostics)
        {
            var node = root.FindNode(diagnostic.Location.SourceSpan);
            if (node is not LiteralExpressionSyntax)
            {
                continue;
            }

            _ = diagnostic.Properties.TryGetValue(
                HardcodedTmpPathAnalyzer.PropRelativeSuffix, out var suffix);

            if (!CanRewrite(suffix) || RequiresConstantContext((LiteralExpressionSyntax)node))
            {
                continue;
            }

            CodeFixRegistration.Register(context, diagnostic, "Replace with Path.GetTempPath()", "ReplaceWithGetTempPath", ct => ReplaceWithGetTempPathAsync(context.Document, root, node, suffix, ct));
        }

        return Task.CompletedTask;
    }

    private static bool CanRewrite(string? suffix)
    {
        return suffix is null
            || !suffix.Contains("/")
            && !suffix.Contains("\\");
    }

    /// <summary>
    ///     True when the literal sits where C# requires a compile-time constant: a const local or field,
    ///     an attribute argument, a default parameter value, or a switch label. GetTempPath is not a
    ///     constant expression there, so the rewrite would not compile.
    /// </summary>
    private static bool RequiresConstantContext(LiteralExpressionSyntax literal)
    {
        foreach (var ancestor in literal.Ancestors())
        {
            if (ancestor is AttributeArgumentSyntax or CaseSwitchLabelSyntax or ConstantPatternSyntax)
            {
                return true;
            }

            if (ancestor is EqualsValueClauseSyntax { Parent: ParameterSyntax })
            {
                return true;
            }

            if (ancestor is LocalDeclarationStatementSyntax localDeclaration)
            {
                return localDeclaration.IsConst;
            }

            if (ancestor is FieldDeclarationSyntax field)
            {
                return field.Modifiers.Any(SyntaxKind.ConstKeyword);
            }

            if (ancestor is StatementSyntax or MemberDeclarationSyntax)
            {
                return false;
            }
        }

        return false;
    }

    private static Task<Document> ReplaceWithGetTempPathAsync(
        Document document,
        SyntaxNode root,
        SyntaxNode node,
        string? suffix,
        CancellationToken cancellationToken)
    {
        _ = cancellationToken;

        var replacement = suffix is { Length: > 0 }
            ? BuildCombineCall(suffix).WithTriviaFrom(node)
            : SyntaxFactory.InvocationExpression(BuildPathMember("GetTempPath")).WithTriviaFrom(node);

        var newRoot = root.ReplaceNode(node, replacement);
        return Task.FromResult(document.WithSyntaxRoot(newRoot));
    }

    private static InvocationExpressionSyntax BuildCombineCall(string suffix)
    {
        return SyntaxFactory.InvocationExpression(
            BuildPathMember("Combine"),
            SyntaxFactory.ArgumentList(
                SyntaxFactory.SeparatedList(
                [
                    SyntaxFactory.Argument(
                        SyntaxFactory.InvocationExpression(BuildPathMember("GetTempPath"))),
                    SyntaxFactory.Argument(
                        SyntaxFactory.LiteralExpression(
                            SyntaxKind.StringLiteralExpression,
                            SyntaxFactory.Literal(suffix)))
                ])));
    }

    private static MemberAccessExpressionSyntax BuildPathMember(string memberName)
    {
        return SyntaxFactory.MemberAccessExpression(
            SyntaxKind.SimpleMemberAccessExpression,
            SyntaxFactory.MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                SyntaxFactory.MemberAccessExpression(
                    SyntaxKind.SimpleMemberAccessExpression,
                    SyntaxFactory.IdentifierName("System"),
                    SyntaxFactory.IdentifierName("IO")),
                SyntaxFactory.IdentifierName("Path")),
            SyntaxFactory.IdentifierName(memberName));
    }
}
