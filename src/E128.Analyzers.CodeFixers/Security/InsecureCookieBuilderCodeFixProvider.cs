using System;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Security;

/// <summary>
///     Code fix for E128283: sets <c lang="csharp">HttpOnly</c> to <c lang="csharp">true</c> and
///     <c lang="csharp">SecurePolicy</c> to <c lang="csharp">Always</c>.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(InsecureCookieBuilderCodeFixProvider))]
[Shared]
public sealed class InsecureCookieBuilderCodeFixProvider : E128CodeFixProviderBase
{
    private const string HttpOnlyPropertyName = "HttpOnly";

    private const string SecurePolicyPropertyName = "SecurePolicy";

    private const string NoneName = "None";

    private const string AlwaysName = "Always";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [InsecureCookieBuilderAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);

        if (node.AncestorsAndSelf().OfType<AssignmentExpressionSyntax>().FirstOrDefault() is not { } assignment
            || Fix(assignment) is not { } fixedAssignment)
        {
            return Task.CompletedTask;
        }

        var newRoot = root.ReplaceNode(assignment, fixedAssignment);

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Use the safe cookie setting",
            nameof(InsecureCookieBuilderCodeFixProvider),
            _ => Task.FromResult(context.Document.WithSyntaxRoot(newRoot)));

        return Task.CompletedTask;
    }

    private static AssignmentExpressionSyntax? Fix(AssignmentExpressionSyntax assignment)
    {
        var name = PropertyName(assignment.Left);

        if (string.Equals(name, HttpOnlyPropertyName, StringComparison.Ordinal))
        {
            return assignment.WithRight(
                SyntaxFactory.LiteralExpression(SyntaxKind.TrueLiteralExpression)
                    .WithTriviaFrom(assignment.Right));
        }

        if (!string.Equals(name, SecurePolicyPropertyName, StringComparison.Ordinal)
            || ReplaceNone(assignment.Right) is not { } safePolicy)
        {
            return null;
        }

        return assignment.WithRight(safePolicy);
    }

    private static string? PropertyName(ExpressionSyntax left)
    {
        return left switch
        {
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            _ => null
        };
    }

    private static ExpressionSyntax? ReplaceNone(ExpressionSyntax expression)
    {
        switch (expression)
        {
            case MemberAccessExpressionSyntax member
                when string.Equals(member.Name.Identifier.ValueText, NoneName, StringComparison.Ordinal):
                return member.WithName(
                    SyntaxFactory.IdentifierName(AlwaysName).WithTriviaFrom(member.Name));

            case IdentifierNameSyntax identifier
                when string.Equals(identifier.Identifier.ValueText, NoneName, StringComparison.Ordinal):
                return SyntaxFactory.IdentifierName(AlwaysName).WithTriviaFrom(identifier);

            case ParenthesizedExpressionSyntax parenthesized
                when ReplaceNone(parenthesized.Expression) is { } inner:
                return parenthesized.WithExpression(inner);

            default:
                return null;
        }
    }
}
