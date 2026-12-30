using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Code fix for E128070: wraps the <c lang="csharp">Rent</c> argument in
///     <c lang="csharp">Math.Min</c> so a large request cannot make the pool allocate an
///     unbounded buffer. The cap comes from the <c lang="text">e128_pool_rent_max_capacity</c> option.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(PoolRentCapacityGuardCodeFixProvider))]
[Shared]
public sealed class PoolRentCapacityGuardCodeFixProvider : E128CodeFixProviderBase
{
    internal const string MaxRentCapacityOptionKey = "e128_pool_rent_max_capacity";

    internal const int DefaultMaxRentCapacity = 1_048_576;

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [PoolRentCapacityGuardAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        var invocation = node as InvocationExpressionSyntax ?? node.FirstAncestorOrSelf<InvocationExpressionSyntax>();

        if (invocation is null || invocation.ArgumentList.Arguments.Count is not 1)
        {
            return;
        }

        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (model is null || ResultIsUsed(invocation, model, context.CancellationToken))
        {
            return;
        }

        var argument = invocation.ArgumentList.Arguments[0];
        var argumentText = argument.Expression.ToString();
        var capText = FixSyntax.FormatCap(ReadCapacity(context.Document, root.SyntaxTree));
        var guardText = $"Math.Min({argumentText}, {capText})";

        CodeFixRegistration.Register(context, diagnostic, $"Guard with {guardText}", nameof(PoolRentCapacityGuardCodeFixProvider), ct => GuardAsync(context.Document, invocation, argument, guardText, ct));
    }

    private static bool ResultIsUsed(InvocationExpressionSyntax invocation, SemanticModel model, CancellationToken cancellationToken)
    {
        if (invocation.Parent is ExpressionStatementSyntax)
        {
            return false;
        }

        if (invocation.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator }
            || model.GetDeclaredSymbol(declarator, cancellationToken) is not ILocalSymbol local
            || declarator.FirstAncestorOrSelf<BlockSyntax>() is not { } scope)
        {
            return true;
        }

        foreach (var identifier in scope.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (string.Equals(identifier.Identifier.ValueText, local.Name, System.StringComparison.Ordinal)
                && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(identifier, cancellationToken).Symbol, local))
            {
                return true;
            }
        }

        return false;
    }

    private static int ReadCapacity(Document document, SyntaxTree syntaxTree)
    {
        var options = document.Project.AnalyzerOptions.AnalyzerConfigOptionsProvider.GetOptions(syntaxTree);

        return OptionReader.ReadInt(options, MaxRentCapacityOptionKey, DefaultMaxRentCapacity, 1);
    }

    private static async Task<Document> GuardAsync(
        Document document,
        InvocationExpressionSyntax invocation,
        ArgumentSyntax argument,
        string guardText,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var replacementArgument = argument
            .WithExpression(SyntaxFactory.ParseExpression(guardText))
            .WithAdditionalAnnotations(Formatter.Annotation);

        var newInvocation = invocation.WithArgumentList(invocation.ArgumentList.WithArguments(
            invocation.ArgumentList.Arguments.Replace(argument, replacementArgument)));

        var newRoot = root.ReplaceNode(invocation, newInvocation);
        newRoot = UsingDirectives.AddIfMissing(newRoot, "System");

        return document.WithSyntaxRoot(newRoot);
    }
}
