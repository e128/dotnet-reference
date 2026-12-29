using System;
using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Design;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(DateTimeDirectUseCodeFixProvider))]
[Shared]
public sealed class DateTimeDirectUseCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [DateTimeDirectUseAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];

        if (root.FindNode(diagnostic.Location.SourceSpan) is not MemberAccessExpressionSyntax memberAccess
            || GetReplacement(memberAccess) is not { } replacement)
        {
            return Task.CompletedTask;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Replace with TimeProvider.System",
            nameof(DateTimeDirectUseCodeFixProvider),
            ct => ApplyFixAsync(context.Document, memberAccess, replacement, ct));

        return Task.CompletedTask;
    }

    private static ExpressionSyntax? GetReplacement(MemberAccessExpressionSyntax memberAccess)
    {
        var typeName = memberAccess.Expression.ToString();
        var memberName = memberAccess.Name.Identifier.ValueText;

        var timeProviderSystem = SyntaxFactory.MemberAccessExpression(
            SyntaxKind.SimpleMemberAccessExpression,
            SyntaxFactory.IdentifierName("TimeProvider"),
            SyntaxFactory.IdentifierName("System"));

        if (string.Equals(typeName, "DateTime", StringComparison.Ordinal))
        {
            return memberName switch
            {
                "UtcNow" => BuildChain(timeProviderSystem, "GetUtcNow", "UtcDateTime"),
                "Now" => BuildChain(timeProviderSystem, "GetLocalNow", "LocalDateTime"),
                "Today" => SyntaxFactory.MemberAccessExpression(
                    SyntaxKind.SimpleMemberAccessExpression,
                    BuildChain(timeProviderSystem, "GetLocalNow", "LocalDateTime"),
                    SyntaxFactory.IdentifierName("Date")),
                _ => null
            };
        }

        return string.Equals(typeName, "DateTimeOffset", StringComparison.Ordinal)
            ? memberName switch
            {
                "UtcNow" => BuildMethodCall(timeProviderSystem, "GetUtcNow"),
                "Now" => BuildMethodCall(timeProviderSystem, "GetLocalNow"),
                _ => null
            }
            : null;
    }

    private static MemberAccessExpressionSyntax BuildChain(
        ExpressionSyntax receiver,
        string methodName,
        string propertyName)
    {
        var call = BuildMethodCall(receiver, methodName);

        return SyntaxFactory.MemberAccessExpression(
            SyntaxKind.SimpleMemberAccessExpression,
            call,
            SyntaxFactory.IdentifierName(propertyName));
    }

    private static InvocationExpressionSyntax BuildMethodCall(
        ExpressionSyntax receiver,
        string methodName)
    {
        return SyntaxFactory.InvocationExpression(
            SyntaxFactory.MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                receiver,
                SyntaxFactory.IdentifierName(methodName)));
    }

    private static async Task<Document> ApplyFixAsync(
        Document document,
        MemberAccessExpressionSyntax memberAccess,
        ExpressionSyntax replacement,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var newRoot = root.ReplaceNode(memberAccess, replacement.WithTriviaFrom(memberAccess));
        return document.WithSyntaxRoot(newRoot);
    }
}
