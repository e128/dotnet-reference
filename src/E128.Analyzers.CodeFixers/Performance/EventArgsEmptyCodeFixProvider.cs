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
///     Code fix for E128276: replaces a parameterless <c lang="csharp">System.EventArgs</c>
///     construction with <c lang="csharp">EventArgs.Empty</c>.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(EventArgsEmptyCodeFixProvider))]
[Shared]
public sealed class EventArgsEmptyCodeFixProvider : E128CodeFixProviderBase
{
    private const string EventArgsName = "EventArgs";

    private const string EmptyMemberName = "Empty";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [EventArgsEmptyAllocationAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        RegisterNodeFix<BaseObjectCreationExpressionSyntax>(
            context,
            root,
            "Use EventArgs.Empty",
            nameof(EventArgsEmptyCodeFixProvider),
            static creation => creation.Initializer is null,
            (creation, cancellationToken) => ReplaceAsync(context.Document, creation, cancellationToken),
            getInnermostNodeForTie: true);

        return Task.CompletedTask;
    }

    private static async Task<Document> ReplaceAsync(
        Document document,
        BaseObjectCreationExpressionSyntax creation,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var replacementText = creation is ObjectCreationExpressionSyntax explicitCreation
            ? explicitCreation.Type.WithoutTrivia().ToFullString() + "." + EmptyMemberName
            : EventArgsName + "." + EmptyMemberName;

        var replacement = SyntaxFactory
            .ParseExpression(replacementText)
            .WithTriviaFrom(creation)
            .WithAdditionalAnnotations(Formatter.Annotation);

        var newRoot = root.ReplaceNode(creation, replacement);
        if (creation is ImplicitObjectCreationExpressionSyntax)
        {
            newRoot = UsingDirectives.AddIfMissing(newRoot, "System");
        }

        return document.WithSyntaxRoot(newRoot);
    }
}
