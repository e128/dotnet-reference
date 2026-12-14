using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace E128.Analyzers.Testing;

/// <summary>
///     Deletes every reported test method in one pass. The batch fixer computes each deletion
///     from the original document and merges the results, so two adjacent deletions edit the same
///     blank line and the merge drops one. This provider applies the deletions one at a time in
///     descending span order, so each deletion sees the document the previous one produced.
/// </summary>
internal sealed class LowValueTestFixAllProvider : FixAllProvider
{
    internal static readonly LowValueTestFixAllProvider Instance = new();

    private LowValueTestFixAllProvider()
    {
    }

    public override async Task<CodeAction?> GetFixAsync(FixAllContext fixAllContext)
    {
        var removals = await CollectRemovalsAsync(fixAllContext).ConfigureAwait(false);

        if (removals.Count is 0)
        {
            return null;
        }

        var title = removals.Count is 1
            ? "Delete the low-value test method"
            : $"Delete {removals.Count.ToString(CultureInfo.InvariantCulture)} low-value test methods";

        return CodeAction.Create(
            title,
            ct => ApplyRemovalsAsync(fixAllContext.Project.Solution, removals, ct),
            nameof(LowValueTestCodeFixProvider));
    }

    private static async Task<List<Removal>> CollectRemovalsAsync(FixAllContext context)
    {
        var removals = new List<Removal>();

        foreach (var (document, diagnostics) in await DocumentsAsync(context).ConfigureAwait(false))
        {
            var root = await document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);

            if (root is null)
            {
                continue;
            }

            foreach (var diagnostic in diagnostics)
            {
                if (root.FindNode(diagnostic.Location.SourceSpan).FirstAncestorOrSelf<MethodDeclarationSyntax>() is { } method
                    && XunitTestHelper.GetFactOrTheoryAttribute(method) is not null)
                {
                    removals.Add(new Removal(document.Id, diagnostic.Location.SourceSpan, method.Identifier.ValueText));
                }
            }
        }

        return removals;
    }

    private static async Task<List<(Document Document, ImmutableArray<Diagnostic> Diagnostics)>>
        DocumentsAsync(FixAllContext context)
    {
        var result = new List<(Document, ImmutableArray<Diagnostic>)>();

        if (context.Scope is FixAllScope.Document && context.Document is not null)
        {
            var diagnostics = await context.GetDocumentDiagnosticsAsync(context.Document).ConfigureAwait(false);

            if (!diagnostics.IsEmpty)
            {
                result.Add((context.Document, diagnostics));
            }

            return result;
        }

        var projects = context.Scope is FixAllScope.Solution
            ? context.Project.Solution.Projects
            : [context.Project];

        foreach (var project in projects)
        {
            foreach (var document in project.Documents)
            {
                var diagnostics = await context.GetDocumentDiagnosticsAsync(document).ConfigureAwait(false);

                if (!diagnostics.IsEmpty)
                {
                    result.Add((document, diagnostics));
                }
            }
        }

        return result;
    }

    private static async Task<Solution> ApplyRemovalsAsync(
        Solution solution,
        List<Removal> removals,
        CancellationToken cancellationToken)
    {
        foreach (var removal in removals.OrderBy(static removal => removal.DocumentId.Id).ThenByDescending(static removal => removal.Span.Start))
        {
            var document = solution.GetDocument(removal.DocumentId);

            if (document is null)
            {
                continue;
            }

            var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);

            if (root is null || removal.Span.End > root.FullSpan.End)
            {
                continue;
            }

            if (root.FindNode(removal.Span).FirstAncestorOrSelf<MethodDeclarationSyntax>() is not { } method
                || !string.Equals(method.Identifier.ValueText, removal.MethodName, StringComparison.Ordinal)
                || XunitTestHelper.GetFactOrTheoryAttribute(method) is null)
            {
                continue;
            }

            solution = solution.WithDocumentSyntaxRoot(document.Id, LowValueTestCodeFixProvider.RemoveMethod(root, method));
        }

        return solution;
    }

    private sealed class Removal(DocumentId documentId, TextSpan span, string methodName)
    {
        internal DocumentId DocumentId { get; } = documentId;

        internal TextSpan Span { get; } = span;

        internal string MethodName { get; } = methodName;
    }
}
