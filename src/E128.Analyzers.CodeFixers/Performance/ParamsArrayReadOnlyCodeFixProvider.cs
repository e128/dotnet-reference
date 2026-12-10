using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace E128.Analyzers.Performance;

/// <summary>
///     Code fix for E128340: changes a read-only params array to a params ReadOnlySpan.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ParamsArrayReadOnlyCodeFixProvider))]
[Shared]
public sealed class ParamsArrayReadOnlyCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [ParamsArrayReadOnlyAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        RegisterNodeFix<ParameterSyntax>(
            context,
            root,
            "Use params ReadOnlySpan",
            nameof(ParamsArrayReadOnlyCodeFixProvider),
            static parameter => parameter.Type is ArrayTypeSyntax && parameter.AttributeLists.Count is 0,
            (parameter, cancellationToken) => RewriteAsync(context.Document, parameter, cancellationToken),
            getInnermostNodeForTie: true);

        return Task.CompletedTask;
    }

    private static async Task<Document> RewriteAsync(
        Document document,
        ParameterSyntax parameter,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null || parameter.Type is not ArrayTypeSyntax array)
        {
            return document;
        }

        var replacementType = SyntaxFactory
            .ParseTypeName("ReadOnlySpan<" + array.ElementType.WithoutTrivia().ToFullString() + ">")
            .WithTriviaFrom(array)
            .WithAdditionalAnnotations(Formatter.Annotation);

        var newRoot = root.ReplaceNode(array, replacementType);
        newRoot = UsingDirectives.AddIfMissing(newRoot, "System");
        return document.WithSyntaxRoot(newRoot);
    }
}
