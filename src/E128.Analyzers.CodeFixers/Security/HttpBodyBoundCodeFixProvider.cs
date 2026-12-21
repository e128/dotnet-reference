using System.Collections.Immutable;
using System.Composition;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace E128.Analyzers.Security;

/// <summary>
///     Code fix for E128227: inserts <c lang="csharp">await</c>
///     <c lang="csharp">&lt;content chain&gt;.LoadIntoBufferAsync(&lt;cap&gt;);</c> immediately before the
///     statement that encloses an awaited read. The cap comes from the
///     <c lang="text">e128_http_body_max_bytes</c> option. A read that is not awaited, a receiver
///     root that is not derivable, a read in a field initializer, and a read inside an
///     expression-bodied function register no action.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(HttpBodyBoundCodeFixProvider))]
[Shared]
public sealed class HttpBodyBoundCodeFixProvider : E128CodeFixProviderBase
{
    internal const string MaxBodyBytesOptionKey = "e128_http_body_max_bytes";

    internal const int DefaultMaxBodyBytes = 134_217_728;

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [HttpBodyReadWithoutSizeBoundAnalyzer.DiagnosticId];

    /// <summary>
    ///     Two inserts in one member are fine as single fixes, but a batch insertion needs a
    ///     dominance guard the provider cannot prove, so fix-all offers nothing.
    /// </summary>
    public override FixAllProvider? GetFixAllProvider()
    {
        return null;
    }

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];

        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not InvocationExpressionSyntax invocation
            || invocation.Expression is not MemberAccessExpressionSyntax access
            || access.Expression is MemberBindingExpressionSyntax
            || !HttpBodyReadWithoutSizeBoundAnalyzer.IsContentReadName(access.Name.Identifier.ValueText)
            || !IsAwaited(invocation)
            || EnclosingStatement(invocation) is not { } statement
            || HttpContentChain.MemberPath(access.Expression).Length is 0)
        {
            return Task.CompletedTask;
        }

        var capText = FormatCap(ReadCap(context.Document, root.SyntaxTree));

        CodeFixRegistration.Register(
            context,
            diagnostic,
            $"Insert LoadIntoBufferAsync({capText})",
            nameof(HttpBodyBoundCodeFixProvider),
            ct => InsertBoundAsync(context.Document, statement, access.Expression.ToFullString(), capText, ct));
        return Task.CompletedTask;
    }

    /// <summary>
    ///     True when an <c lang="csharp">await</c> encloses the read inside the same function, so the
    ///     inserted <c lang="csharp">await</c> lands in an awaitable context.
    /// </summary>
    private static bool IsAwaited(SyntaxNode node)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (current is AwaitExpressionSyntax)
            {
                return true;
            }

            if (current is StatementSyntax or MemberDeclarationSyntax or AnonymousFunctionExpressionSyntax
                or LocalFunctionStatementSyntax or EqualsValueClauseSyntax or AccessorDeclarationSyntax)
            {
                return false;
            }
        }

        return false;
    }

    /// <summary>
    ///     Returns the innermost statement that encloses the read. A field initializer, an
    ///     accessor expression, and an expression-bodied function boundary register nothing,
    ///     because the statement that encloses the read cannot host the insert. A statement that
    ///     is the whole body of a braceless construction, such as an if body, registers nothing,
    ///     because the insert needs a statement list around the statement.
    /// </summary>
    private static StatementSyntax? EnclosingStatement(SyntaxNode node)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (current is StatementSyntax statement)
            {
                return statement.Parent is BlockSyntax or SwitchSectionSyntax ? statement : null;
            }

            if (current is MemberDeclarationSyntax or AnonymousFunctionExpressionSyntax
                or LocalFunctionStatementSyntax or EqualsValueClauseSyntax or AccessorDeclarationSyntax)
            {
                return null;
            }
        }

        return null;
    }

    private static int ReadCap(Document document, SyntaxTree syntaxTree)
    {
        var options = document.Project.AnalyzerOptions.AnalyzerConfigOptionsProvider.GetOptions(syntaxTree);

        return options.TryGetValue(MaxBodyBytesOptionKey, out var rawValue)
               && int.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var capacity)
               && capacity > 0
            ? capacity
            : DefaultMaxBodyBytes;
    }

    private static string FormatCap(int capacity)
    {
        return capacity.ToString("N0", CultureInfo.InvariantCulture).Replace(',', '_');
    }

    private static async Task<Document> InsertBoundAsync(
        Document document,
        StatementSyntax statement,
        string receiverText,
        string capText,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var bound = SyntaxFactory.ParseStatement($"await {receiverText}.LoadIntoBufferAsync({capText});")
            .WithLeadingTrivia(FixSyntax.TrailingWhitespace(statement.GetLeadingTrivia()))
            .WithTrailingTrivia(SyntaxFactory.LineFeed)
            .WithAdditionalAnnotations(Formatter.Annotation);

        var newRoot = root.InsertNodesBefore(statement, new[] { bound });

        return newRoot is null ? document : document.WithSyntaxRoot(newRoot);
    }
}
