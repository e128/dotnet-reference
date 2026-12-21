using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(IpAddressIsValidCodeFixProvider))]
[Shared]
public sealed class IpAddressIsValidCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [IpAddressIsValidAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not InvocationExpressionSyntax invocation
            || invocation.Expression is not MemberAccessExpressionSyntax memberAccess)
        {
            return;
        }

        var rootAndModel = await FixSyntax.GetRootAndSemanticModelAsync(context.Document, context.CancellationToken).ConfigureAwait(false);
        if (rootAndModel is null)
        {
            return;
        }

        var semanticModel = rootAndModel.Value.SemanticModel;
        var types = MetadataTypes.Find(semanticModel.Compilation, IpAddressIsValidAnalyzer.IpAddressMetadataName);
        if (IpAddressIsValidAnalyzer.TryMatch(invocation, semanticModel, types, context.CancellationToken) is not { } match
            || !IpAddressIsValidAnalyzer.HasRemedy(semanticModel.Compilation, match.RemedyName))
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Use IPAddress." + match.RemedyName,
            nameof(IpAddressIsValidCodeFixProvider),
            _ => Task.FromResult(ApplyFix(context.Document, root, invocation, memberAccess, match)));
    }

    private static Document ApplyFix(
        Document document,
        SyntaxNode root,
        InvocationExpressionSyntax invocation,
        MemberAccessExpressionSyntax memberAccess,
        IpAddressIsValidAnalyzer.IpMatch match)
    {
        var replacement = SyntaxFactory.InvocationExpression(
            memberAccess.WithName(SyntaxFactory.IdentifierName(match.RemedyName)),
            SyntaxFactory.ArgumentList(
                SyntaxFactory.SingletonSeparatedList(SyntaxFactory.Argument(match.Input))))
            .WithTriviaFrom(invocation);
        return document.WithSyntaxRoot(root.ReplaceNode(invocation, replacement));
    }
}
