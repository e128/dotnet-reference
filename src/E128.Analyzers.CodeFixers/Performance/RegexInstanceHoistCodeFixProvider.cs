using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

/// <summary>
///     Code fix for E128210: moves the reported <c lang="csharp">Regex</c> creation out of the
///     loop. A creation that initializes a loop local moves with its declaration. Every other
///     creation is hoisted into a local declared immediately before the loop.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(RegexInstanceHoistCodeFixProvider))]
[Shared]
public sealed class RegexInstanceHoistCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [RegexInstanceInLoopAnalyzer.DiagnosticId];

    /// <summary>
    ///     Fix All stays off. The declaration hoist removes a statement from the loop, and a
    ///     batch computed from one snapshot would collide with that removal.
    /// </summary>
    public override FixAllProvider? GetFixAllProvider()
    {
        return null;
    }

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true)
                is not BaseObjectCreationExpressionSyntax creation)
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null)
        {
            return;
        }

        var loop = LoopContext.FindEnclosingLoop(creation);
        if (loop is null)
        {
            return;
        }

        var newRoot = TryRewrite(root, loop, creation, semanticModel, context.CancellationToken);
        if (newRoot is null)
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Hoist the Regex instance",
            nameof(RegexInstanceHoistCodeFixProvider),
            _ => Task.FromResult(context.Document.WithSyntaxRoot(newRoot)));
    }

    private static SyntaxNode? TryRewrite(
        SyntaxNode root,
        StatementSyntax loop,
        BaseObjectCreationExpressionSyntax creation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (FindHoistedDeclaration(loop, creation) is { } declaration)
        {
            return LoopHoistHelper.TryHoistDeclaration(
                root,
                loop,
                declaration,
                semanticModel,
                cancellationToken);
        }

        return LoopHoistHelper.TryHoistExpression(
            root,
            loop,
            creation,
            ["regex", "value"],
            semanticModel,
            cancellationToken);
    }

    private static LocalDeclarationStatementSyntax? FindHoistedDeclaration(
        StatementSyntax loop,
        BaseObjectCreationExpressionSyntax creation)
    {
        if (creation.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator }
            || declarator.Parent is not VariableDeclarationSyntax { Parent: LocalDeclarationStatementSyntax declaration }
            || declaration.Declaration.Variables.Count is not 1
            || !loop.Span.Contains(declaration.Span))
        {
            return null;
        }

        return declaration;
    }
}
