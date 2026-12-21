using System;
using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Code fix for E128189: wraps the statements after a <c lang="csharp">GCHandle.Alloc</c> call
///     in a try block and frees the handle in finally.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(GcHandleFreeCodeFixProvider))]
[Shared]
public sealed class GcHandleFreeCodeFixProvider : E128CodeFixProviderBase
{
    private const string AllocName = "Alloc";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [GcHandleFreeAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];

        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not InvocationExpressionSyntax alloc
            || !IsAllocName(alloc.Expression)
            || alloc.FirstAncestorOrSelf<StatementSyntax>() is not { } acquisition
            || !TryFinallyWrapHelper.TryGetWrapRegion(acquisition, out var block, out var index)
            || GetHandleName(alloc) is not { } handleName)
        {
            return Task.CompletedTask;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Free the handle in finally",
            nameof(GcHandleFreeCodeFixProvider),
            ct => FixAsync(context.Document, block, index, handleName, ct));

        return Task.CompletedTask;
    }

    private static bool IsAllocName(ExpressionSyntax expression)
    {
        var name = expression switch
        {
            MemberAccessExpressionSyntax access => access.Name,
            IdentifierNameSyntax identifier => identifier,
            _ => null
        };

        return name is not null && string.Equals(name.Identifier.ValueText, AllocName, StringComparison.Ordinal);
    }

    private static string? GetHandleName(InvocationExpressionSyntax alloc)
    {
        return alloc.Parent switch
        {
            EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator } => declarator.Identifier.ValueText,
            AssignmentExpressionSyntax assignment when assignment.Right == alloc => assignment.Left.ToString(),
            _ => null
        };
    }

    private static Task<Document> FixAsync(
        Document document,
        BlockSyntax block,
        int index,
        string handleName,
        CancellationToken cancellationToken)
    {
        var free = SyntaxFactory.ParseStatement($"{handleName}.Free();");

        return TryFinallyWrapHelper.WrapAfterAsync(document, block, index, [free], cancellationToken);
    }
}
