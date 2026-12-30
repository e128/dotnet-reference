using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(OceWhenTokenFilterCodeFixProvider))]
[Shared]
public sealed class OceWhenTokenFilterCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [OceWhenTokenFilterAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan);

        var catchClause = node.FirstAncestorOrSelf<CatchClauseSyntax>();
        if (catchClause is null
            || FinalRethrowTokenReceiver(catchClause) is not { } receiver
            || catchClause.Parent is not TryStatementSyntax parentTry)
        {
            return;
        }

        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken);
        var token = model?.GetOperation(receiver, context.CancellationToken);
        if (!IsNeverCanceled(token) && !IsPlainTokenInEmptyTry(parentTry, token))
        {
            return;
        }

        CodeFixRegistration.Register(context, diagnostic, "Remove negated token-state filter", nameof(OceWhenTokenFilterCodeFixProvider), ct => RemoveFilterAsync(context.Document, root, catchClause, ct));
    }

    private static ExpressionSyntax? FinalRethrowTokenReceiver(CatchClauseSyntax catchClause)
    {
        return catchClause.Filter is { ContainsDirectives: false } filter
               && catchClause.Block.Statements.Count is 1
               && catchClause.Block.Statements[0] is ThrowStatementSyntax { Expression: null }
               && catchClause.Parent is TryStatementSyntax parentTry
               && parentTry.Catches.LastOrDefault() == catchClause
               && ExpressionUnwrapper.Parentheses(filter.FilterExpression) is PrefixUnaryExpressionSyntax negated
               && ExpressionUnwrapper.Parentheses(negated.Operand) is MemberAccessExpressionSyntax access
            ? access.Expression
            : null;
    }

    private static bool IsPlainTokenInEmptyTry(TryStatementSyntax parentTry, IOperation? token)
    {
        return parentTry.Block.Statements.Count is 0
               && token is ILocalReferenceOperation or IParameterReferenceOperation;
    }

    private static bool IsNeverCanceled(IOperation? token)
    {
        return token is IDefaultValueOperation
               || (token is IPropertyReferenceOperation { Property: { IsStatic: true } property }
                   && string.Equals(property.Name, "None", System.StringComparison.Ordinal)
                   && TypeSymbols.IsNamed(property.ContainingType, "CancellationToken", "System.Threading"));
    }

    private static Task<Document> RemoveFilterAsync(
        Document document,
        SyntaxNode root,
        CatchClauseSyntax catchClause,
        CancellationToken cancellationToken)
    {
        _ = cancellationToken;

        if (catchClause.Declaration is not { } declaration || catchClause.Filter is not { } filter)
        {
            return Task.FromResult(document);
        }

        var newCatchClause = catchClause
            .WithFilter(null)
            .WithDeclaration(declaration.WithTrailingTrivia(filter.GetTrailingTrivia()));

        var newRoot = root.ReplaceNode(catchClause, newCatchClause);
        return Task.FromResult(document.WithSyntaxRoot(newRoot));
    }
}
