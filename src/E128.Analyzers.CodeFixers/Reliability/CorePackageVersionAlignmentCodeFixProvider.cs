using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Text;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Raises a lagging <c lang="xml">PackageVersion</c> in <c lang="xml">Directory.Packages.props</c>
///     to the version that E128326 named. The edit replaces the text of the version value and
///     nothing else, so formatting and every other line stay as they were. Fix all aligns every
///     reported pin in the project or solution.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(CorePackageVersionAlignmentCodeFixProvider))]
[Shared]
public sealed class CorePackageVersionAlignmentCodeFixProvider : CodeFixProvider
{
    private const string EquivalenceKey = nameof(CorePackageVersionAlignmentCodeFixProvider);

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [CorePackageVersionAlignmentAnalyzer.DiagnosticId];

    public override FixAllProvider GetFixAllProvider()
    {
        return AlignAllProvider.Instance;
    }

    public override Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var diagnostic = context.Diagnostics[0];
        if (!TryGetTarget(diagnostic, out var target))
        {
            return Task.CompletedTask;
        }

        var document = context.TextDocument;
        context.RegisterCodeFix(
            CodeAction.Create(
                $"Align to {target}",
                cancellationToken => AlignAsync(document, [diagnostic], cancellationToken),
                EquivalenceKey),
            diagnostic);
        return Task.CompletedTask;
    }

    private static bool TryGetTarget(Diagnostic diagnostic, out string target)
    {
        target = string.Empty;
        if (!diagnostic.Properties.TryGetValue(CorePackageVersionAlignmentAnalyzer.TargetVersionKey, out var value)
            || value is null)
        {
            return false;
        }

        target = value;
        return value.Length > 0;
    }

    private static async Task<Solution> AlignAsync(
        TextDocument document,
        IEnumerable<Diagnostic> diagnostics,
        CancellationToken cancellationToken)
    {
        var aligned = await AlignTextAsync(document, diagnostics, cancellationToken).ConfigureAwait(false);
        return document.Project.Solution.WithAdditionalDocumentText(document.Id, aligned);
    }

    private static async Task<SourceText> AlignTextAsync(
        TextDocument document,
        IEnumerable<Diagnostic> diagnostics,
        CancellationToken cancellationToken)
    {
        var text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);

        var changes = diagnostics
            .Where(static diagnostic => TryGetTarget(diagnostic, out _))
            .GroupBy(static diagnostic => diagnostic.Location.SourceSpan)
            .Select(static group =>
            {
                _ = TryGetTarget(group.First(), out var target);
                return new TextChange(group.Key, target);
            })
            .OrderBy(static change => change.Span.Start);
        return text.WithChanges(changes);
    }

    private sealed class AlignAllProvider : FixAllProvider
    {
        internal static readonly AlignAllProvider Instance = new();

        public override IEnumerable<FixAllScope> GetSupportedFixAllScopes()
        {
            return [FixAllScope.Project, FixAllScope.Solution];
        }

        public override Task<CodeAction?> GetFixAsync(FixAllContext fixAllContext)
        {
            if (fixAllContext is null)
            {
                throw new ArgumentNullException(nameof(fixAllContext));
            }

            return Task.FromResult<CodeAction?>(CodeAction.Create(
                "Align every core package version",
                cancellationToken => AlignAllAsync(fixAllContext, cancellationToken),
                EquivalenceKey));
        }

        private static async Task<Solution> AlignAllAsync(
            FixAllContext fixAllContext,
            CancellationToken cancellationToken)
        {
            var solution = fixAllContext.Solution;
            var projects = fixAllContext.Scope is FixAllScope.Solution
                ? solution.Projects
                : [fixAllContext.Project];

            var handled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var project in projects)
            {
                solution = await AlignProjectAsync(fixAllContext, project, solution, handled, cancellationToken)
                    .ConfigureAwait(false);
            }

            return solution;
        }

        private static async Task<Solution> AlignProjectAsync(
            FixAllContext fixAllContext,
            Project project,
            Solution solution,
            HashSet<string> handled,
            CancellationToken cancellationToken)
        {
            var diagnostics = await fixAllContext.GetAllDiagnosticsAsync(project).ConfigureAwait(false);
            foreach (var byFile in GroupByFile(diagnostics))
            {
                var document = FindDocument(project, byFile.Key);
                if (document is null || !handled.Add(byFile.Key))
                {
                    continue;
                }

                var aligned = await AlignTextAsync(document, byFile.Value, cancellationToken).ConfigureAwait(false);
                solution = solution.WithAdditionalDocumentText(document.Id, aligned);
            }

            return solution;
        }

        private static Dictionary<string, List<Diagnostic>> GroupByFile(IEnumerable<Diagnostic> diagnostics)
        {
            var byFile = new Dictionary<string, List<Diagnostic>>(StringComparer.OrdinalIgnoreCase);
            foreach (var diagnostic in diagnostics)
            {
                var path = diagnostic.Location.GetLineSpan().Path;
                if (!byFile.TryGetValue(path, out var members))
                {
                    members = [];
                    byFile.Add(path, members);
                }

                members.Add(diagnostic);
            }

            return byFile;
        }

        private static TextDocument? FindDocument(Project project, string path)
        {
            foreach (var document in project.AdditionalDocuments)
            {
                if (string.Equals(document.FilePath, path, StringComparison.OrdinalIgnoreCase))
                {
                    return document;
                }
            }

            return null;
        }
    }
}
