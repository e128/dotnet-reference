using System;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

/// <summary>
///     Code fix for E128372: replaces <c lang="csharp">certificate.RawData</c> with
///     <c lang="csharp">certificate.RawDataMemory.Span</c>. The fix declines when the receiver is not an
///     <c lang="csharp">X509Certificate2</c> with a <c lang="csharp">RawDataMemory</c> member, and when the
///     span form would not compile in the surrounding code, such as an assignment to a
///     <c lang="csharp">byte[]</c>.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(CertificateRawDataCopyCodeFixProvider))]
[Shared]
public sealed class CertificateRawDataCopyCodeFixProvider : E128CodeFixProviderBase
{
    private const string SpanName = "Span";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [CertificateRawDataCopyAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];

        var token = root.FindToken(diagnostic.Location.SourceSpan.End - 1);
        if (token.Parent?.Parent is not MemberAccessExpressionSyntax access
            || !string.Equals(access.Name.Identifier.ValueText, CertificateRawDataCopyAnalyzer.RawDataName, StringComparison.Ordinal))
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel?.GetSymbolInfo(access, context.CancellationToken).Symbol is not IPropertySymbol property
            || !CertificateRawDataCopyAnalyzer.HasRawDataMemory(property.ContainingType))
        {
            return;
        }

        var fixedDocument = await ReplaceAsync(context.Document, root, access, context.CancellationToken).ConfigureAwait(false);
        if (fixedDocument is null)
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Read RawDataMemory.Span",
            nameof(CertificateRawDataCopyCodeFixProvider),
            _ => Task.FromResult(fixedDocument));
    }

    private static async Task<Document?> ReplaceAsync(
        Document document,
        SyntaxNode root,
        MemberAccessExpressionSyntax access,
        CancellationToken cancellationToken)
    {
        var marker = new SyntaxAnnotation();
        var memory = SyntaxFactory.MemberAccessExpression(
            SyntaxKind.SimpleMemberAccessExpression,
            access.Expression,
            SyntaxFactory.IdentifierName(CertificateRawDataCopyAnalyzer.RawDataMemoryName));
        var replacement = SyntaxFactory
            .MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, memory, SyntaxFactory.IdentifierName(SpanName))
            .WithTriviaFrom(access)
            .WithAdditionalAnnotations(marker);

        var newDocument = document.WithSyntaxRoot(root.ReplaceNode(access, replacement));
        return await CompilesAsync(newDocument, marker, cancellationToken).ConfigureAwait(false) ? newDocument : null;
    }

    private static async Task<bool> CompilesAsync(
        Document document,
        SyntaxAnnotation marker,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        var model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        var node = root?.GetAnnotatedNodes(marker).FirstOrDefault();
        if (root is null || model is null || node is null)
        {
            return false;
        }

        var scope = node.FirstAncestorOrSelf<MemberDeclarationSyntax>() is { } member ? member.Span : root.Span;
        return !model
            .GetDiagnostics(scope, cancellationToken)
            .Any(static item => item.Severity is DiagnosticSeverity.Error);
    }
}
