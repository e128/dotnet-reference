using System;
using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace E128.Analyzers.Security;

/// <summary>
///     Code fix for E128266: restores the full <c lang="csharp">X509VerificationFlags</c> value. A simple
///     assignment of a nonzero weakening constant becomes <c lang="csharp">NoFlag</c> and a compound
///     <c lang="csharp">|=</c> statement is deleted. A RevocationMode assignment and a discarded chain
///     Build result register no action, because the trust decision stays with the caller.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ChainVerificationFlagsCodeFixProvider))]
[Shared]
public sealed class ChainVerificationFlagsCodeFixProvider : E128CodeFixProviderBase
{
    private const string PolicyTypeName = "X509ChainPolicy";

    private const string PolicyTypeNamespace = "System.Security.Cryptography.X509Certificates";

    private const string VerificationFlagsPropertyName = "VerificationFlags";

    private const string NoFlagText = "X509VerificationFlags.NoFlag";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [CertificateChainBypassAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];

        if (root.FindNode(diagnostic.Location.SourceSpan) is not AssignmentExpressionSyntax assignment
            || !(assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
                || assignment.IsKind(SyntaxKind.OrAssignmentExpression)))
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null
            || !TryResolveProperty(assignment, semanticModel, context.CancellationToken))
        {
            return;
        }

        if (assignment.IsKind(SyntaxKind.SimpleAssignmentExpression))
        {
            var constant = semanticModel.GetConstantValue(assignment.Right, context.CancellationToken);

            if (constant is not { HasValue: true, Value: int value } || value is 0)
            {
                return;
            }

            CodeFixRegistration.Register(
                context,
                diagnostic,
                $"Use {NoFlagText}",
                nameof(ChainVerificationFlagsCodeFixProvider),
                ct => ReplaceRightAsync(context.Document, assignment, ct));

            return;
        }

        RegisterCompoundRemoval(context, diagnostic, assignment);
    }

    private static void RegisterCompoundRemoval(
        CodeFixContext context,
        Diagnostic diagnostic,
        AssignmentExpressionSyntax assignment)
    {
        if (assignment.Parent is not ExpressionStatementSyntax { } statement
            || !CertificateValidationBypassCodeFixProvider.CanRemoveStatement(statement))
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Remove the weakened flags",
            nameof(ChainVerificationFlagsCodeFixProvider),
            ct => RemoveStatementAsync(context.Document, statement, ct));
    }

    private static bool TryResolveProperty(
        AssignmentExpressionSyntax assignment,
        SemanticModel? semanticModel,
        CancellationToken cancellationToken)
    {
        return semanticModel?.GetSymbolInfo(assignment.Left, cancellationToken).Symbol is IPropertySymbol property
               && string.Equals(property.Name, VerificationFlagsPropertyName, StringComparison.Ordinal)
               && FipsSymbolHelpers.IsType(property.ContainingType, PolicyTypeName, PolicyTypeNamespace);
    }

    private static async Task<Document> ReplaceRightAsync(
        Document document,
        AssignmentExpressionSyntax assignment,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var replacement = SyntaxFactory.ParseExpression(NoFlagText)
            .WithTriviaFrom(assignment.Right)
            .WithAdditionalAnnotations(Formatter.Annotation);

        var replaced = root.ReplaceNode(assignment, assignment.WithRight(replacement));
        if (replaced is null)
        {
            return document;
        }

        var newRoot = UsingDirectives.AddIfMissing(replaced, PolicyTypeNamespace);

        return document.WithSyntaxRoot(newRoot);
    }

    private static async Task<Document> RemoveStatementAsync(
        Document document,
        ExpressionStatementSyntax statement,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var newRoot = root.RemoveNode(statement, SyntaxRemoveOptions.KeepNoTrivia);

        return newRoot is null ? document : document.WithSyntaxRoot(newRoot);
    }
}
