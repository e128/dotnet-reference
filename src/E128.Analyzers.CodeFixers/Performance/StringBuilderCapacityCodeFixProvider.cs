using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Performance;

/// <summary>
///     Code fix for E128215: passes the loop count the analyzer already computed as the
///     initial capacity of the reported <c lang="csharp">StringBuilder</c> creation.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(StringBuilderCapacityCodeFixProvider))]
[Shared]
public sealed class StringBuilderCapacityCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [StringBuilderCapacityAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null)
        {
            return;
        }

        foreach (var diagnostic in context.Diagnostics)
        {
            if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true)
                    is not BaseObjectCreationExpressionSyntax creation)
            {
                continue;
            }

            var newRoot = TryRewrite(root, creation, semanticModel, context.CancellationToken);
            if (newRoot is null)
            {
                continue;
            }

            CodeFixRegistration.Register(
                context,
                diagnostic,
                "Pass an initial capacity",
                nameof(StringBuilderCapacityCodeFixProvider),
                _ => Task.FromResult(context.Document.WithSyntaxRoot(newRoot)));
        }
    }

    private static SyntaxNode? TryRewrite(
        SyntaxNode root,
        BaseObjectCreationExpressionSyntax creation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (creation.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator }
            || declarator.Parent is not VariableDeclarationSyntax { Parent: LocalDeclarationStatementSyntax declaration }
            || declaration.Declaration.Variables.Count is not 1
            || declaration.Declaration.Variables[0] != declarator
            || semanticModel.GetDeclaredSymbol(declarator, cancellationToken) is not ILocalSymbol local)
        {
            return null;
        }

        var loop = LoopCount.TryGetNextFillLoop(
            declaration,
            local,
            StringBuilderCapacityAnalyzer.AppendMethods,
            semanticModel,
            cancellationToken);
        if (loop is null
            || LoopCount.TryGetCount(loop, semanticModel, cancellationToken) is not { } count)
        {
            return null;
        }

        var capacity = SyntaxFactory.ParseExpression(count);
        if (capacity.ContainsDiagnostics)
        {
            return null;
        }

        var newCreation = creation.WithArgumentList(
            SyntaxFactory.ArgumentList(
                SyntaxFactory.SingletonSeparatedList(SyntaxFactory.Argument(capacity.WithoutTrivia()))));

        return root.ReplaceNode(creation, newCreation);
    }
}
