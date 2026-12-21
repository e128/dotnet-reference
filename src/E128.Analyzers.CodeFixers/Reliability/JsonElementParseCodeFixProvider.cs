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
///     Code fix for E128414: rewrites <c lang="csharp">JsonSerializer.Deserialize&lt;JsonElement&gt;</c>
///     and a <c lang="csharp">JsonDocument.Parse</c> local that returns
///     <c lang="csharp">RootElement.Clone()</c> to <c lang="csharp">JsonElement.Parse</c> when
///     default options apply. The fix re-runs the analyzer's match and declines an options
///     argument or a document shape that does not qualify.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(JsonElementParseCodeFixProvider))]
[Shared]
public sealed class JsonElementParseCodeFixProvider : E128CodeFixProviderBase
{
    private const string Title = "Use JsonElement.Parse";

    private const string JsonElementName = "JsonElement";

    private const string ParseName = "Parse";

    private const string Namespace = "System.Text.Json";

    private const string ReadOnlyMemoryMetadataName = "System.ReadOnlyMemory`1";

    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [JsonElementParseAnalyzer.DiagnosticId];

    /// <inheritdoc />
    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        RegisterNodeFix<InvocationExpressionSyntax>(
            context,
            root,
            Title,
            nameof(JsonElementParseCodeFixProvider),
            (invocation, cancellationToken) => RewriteAsync(context.Document, invocation, cancellationToken),
            getInnermostNodeForTie: true);

        return Task.CompletedTask;
    }

    private static async Task<Document> RewriteAsync(
        Document document,
        InvocationExpressionSyntax invocation,
        CancellationToken cancellationToken)
    {
        var rootAndModel = await FixSyntax.GetRootAndSemanticModelAsync(document, cancellationToken).ConfigureAwait(false);
        if (rootAndModel is null)
        {
            return document;
        }

        var (root, semanticModel) = rootAndModel.Value;

        if (JsonElementParseAnalyzer.TryMatchSerializer(invocation, semanticModel, cancellationToken) is { } input)
        {
            return RewriteSerializer(document, root, invocation, BuildParseInvocation(input));
        }

        if (JsonElementParseAnalyzer.TryMatchDocument(invocation, semanticModel, cancellationToken) is { } match)
        {
            return RewriteDocument(
                document,
                root,
                match,
                BuildParseInvocation(ParseInput(match.Input, semanticModel, cancellationToken)));
        }

        return document;
    }

    private static ExpressionSyntax ParseInput(
        ExpressionSyntax input,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var type = semanticModel.GetTypeInfo(input, cancellationToken).Type;
        var memoryTypes = MetadataTypes.Find(semanticModel.Compilation, ReadOnlyMemoryMetadataName);
        return MetadataTypes.ContainsOriginalDefinition(memoryTypes, type)
            ? SpanAccess(input)
            : input;
    }

    private static MemberAccessExpressionSyntax SpanAccess(ExpressionSyntax input)
    {
        var receiver = input.WithoutTrivia();
        var target = receiver is IdentifierNameSyntax or MemberAccessExpressionSyntax
            or InvocationExpressionSyntax or ElementAccessExpressionSyntax
            ? receiver
            : SyntaxFactory.ParenthesizedExpression(receiver);
        return SyntaxFactory.MemberAccessExpression(
            SyntaxKind.SimpleMemberAccessExpression,
            target,
            SyntaxFactory.IdentifierName("Span"));
    }

    private static Document RewriteSerializer(
        Document document,
        SyntaxNode root,
        InvocationExpressionSyntax invocation,
        InvocationExpressionSyntax parseInvocation)
    {
        var newRoot = root.ReplaceNode(invocation, parseInvocation.WithTriviaFrom(invocation));
        return document.WithSyntaxRoot(UsingDirectives.AddIfMissing(newRoot, Namespace));
    }

    private static Document RewriteDocument(
        Document document,
        SyntaxNode root,
        JsonElementParseAnalyzer.DocumentMatch match,
        InvocationExpressionSyntax parseInvocation)
    {
        var replacement = SyntaxFactory.ReturnStatement(parseInvocation).WithTriviaFrom(match.ReturnStatement);
        var statements = match.Block.Statements
            .Replace(match.ReturnStatement, replacement)
            .RemoveAt(match.DeclarationIndex);
        var newRoot = root.ReplaceNode(match.Block, match.Block.WithStatements(statements));

        return document.WithSyntaxRoot(UsingDirectives.AddIfMissing(newRoot, Namespace));
    }

    private static InvocationExpressionSyntax BuildParseInvocation(ExpressionSyntax input)
    {
        return SyntaxFactory.InvocationExpression(
            SyntaxFactory.MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                SyntaxFactory.IdentifierName(JsonElementName),
                SyntaxFactory.IdentifierName(ParseName)),
            SyntaxFactory.ArgumentList(
                SyntaxFactory.SingletonSeparatedList(
                    SyntaxFactory.Argument(input.WithoutTrivia()))));
    }
}
