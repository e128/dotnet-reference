using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace E128.Analyzers.Security;

/// <summary>
///     Code fix for E128267: bounds the decompression loop the analyzer reports. The fix declares
///     <c lang="csharp">var total = 0;</c> before the loop and, after every MemoryStream write
///     statement inside the loop, adds the written count to the total and throws past the cap.
///     The cap comes from the <c lang="text">e128_decompression_max_output_bytes</c> option. The
///     CopyTo shape and a write count that is not an identifier or a literal register no action.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(DecompressionBoundCodeFixProvider))]
[Shared]
public sealed class DecompressionBoundCodeFixProvider : E128CodeFixProviderBase
{
    internal const string MaxOutputBytesOptionKey = "e128_decompression_max_output_bytes";

    internal const int DefaultMaxOutputBytes = 1_073_741_824;

    private const string MemoryStreamMetadataName = "System.IO.MemoryStream";

    private const int WriteArgumentCount = 3;

    private const int CountArgumentIndex = 2;

    private const string ThrowIfTypeName = "System.ArgumentOutOfRangeException";

    private const string ThrowIfMemberName = "ThrowIfGreaterThan";

    private static readonly string[] WriteNames = ["Write", "WriteAsync"];

    private static readonly string[] TotalNameCandidates = ["total", "bytesTotal"];

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [DecompressionWithoutBoundAnalyzer.DiagnosticId];

    /// <summary>
    ///     The insertions sit inside a loop body, so a batch merge needs a dominance guard the
    ///     provider cannot prove, and fix-all offers nothing.
    /// </summary>
    public override FixAllProvider? GetFixAllProvider()
    {
        return null;
    }

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];

        if (root.FindNode(diagnostic.Location.SourceSpan) is not StatementSyntax loop
            || loop.Parent is not BlockSyntax block)
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel is null
            || !CompilationSupportsThrowIf(semanticModel.Compilation)
            || CollectWriteStatements(loop, semanticModel, context.CancellationToken) is not { Count: > 0 } writes
            || PickTotalName(loop, semanticModel) is not { } totalName)
        {
            return;
        }

        var capText = FormatCap(ReadCap(context.Document, root.SyntaxTree));

        CodeFixRegistration.Register(
            context,
            diagnostic,
            $"Track the output total and throw past {capText}",
            nameof(DecompressionBoundCodeFixProvider),
            ct => RewriteAsync(context.Document, block, loop, writes, totalName, capText, ct));
    }

    /// <summary>
    ///     True when the compilation carries the static
    ///     <c lang="csharp">ArgumentOutOfRangeException.ThrowIfGreaterThan</c> member, so the emitted
    ///     bound binds and the analyzer accepts it as a running-total bound.
    /// </summary>
    private static bool CompilationSupportsThrowIf(Compilation compilation)
    {
        return compilation.GetTypeByMetadataName(ThrowIfTypeName)?.GetMembers(ThrowIfMemberName)
            .OfType<IMethodSymbol>()
            .Any(static method => method.IsStatic) is true;
    }

    /// <summary>
    ///     Collects the MemoryStream write statements inside the loop in descending document
    ///     order. One write with an unusable count declines the whole fix, because a partial
    ///     bound leaves the loop unbounded.
    /// </summary>
    private static ImmutableList<WriteTarget> CollectWriteStatements(
        StatementSyntax loop,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var writes = ImmutableList.CreateBuilder<WriteTarget>();

        if (semanticModel.Compilation.GetTypeByMetadataName(MemoryStreamMetadataName) is not { } memoryStream)
        {
            return writes.ToImmutable();
        }

        foreach (var invocation in loop.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (invocation.Expression is not MemberAccessExpressionSyntax access
                || !IsWriteName(access.Name.Identifier.ValueText)
                || !SymbolEqualityComparer.Default.Equals(
                    semanticModel.GetTypeInfo(access.Expression, cancellationToken).Type, memoryStream)
                || invocation.ArgumentList.Arguments.Count is not WriteArgumentCount
                || WriteStatementOf(invocation, loop) is not { } statement)
            {
                continue;
            }

            if (!FixSyntax.IsInStatementList(statement))
            {
                return [];
            }

            if (CountText(invocation.ArgumentList.Arguments[CountArgumentIndex].Expression) is not { } countText)
            {
                return [];
            }

            writes.Add(new WriteTarget(statement, countText));
        }

        return [.. writes.OrderByDescending(static write => write.WriteStatement.SpanStart)];
    }

    private static bool IsWriteName(string name)
    {
        foreach (var candidate in WriteNames)
        {
            if (string.Equals(candidate, name, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Returns the count text when the count argument is an identifier or a numeric literal.
    ///     The written count is the bytes the loop adds to the total.
    /// </summary>
    private static string? CountText(ExpressionSyntax count)
    {
        var unwrapped = ExpressionUnwrapper.Parentheses(count);

        return unwrapped is IdentifierNameSyntax or LiteralExpressionSyntax
            ? unwrapped.ToString()
            : null;
    }

    /// <summary>
    ///     Returns the expression statement that carries the write, stopping at the loop boundary.
    ///     A write inside a lambda or a local function has no statement the fix can follow.
    /// </summary>
    private static ExpressionStatementSyntax? WriteStatementOf(InvocationExpressionSyntax invocation, StatementSyntax loop)
    {
        for (var current = invocation.Parent; current is not null && !ReferenceEquals(current, loop.Parent); current = current.Parent)
        {
            if (current is ExpressionStatementSyntax statement)
            {
                return statement;
            }

            if (current is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)
            {
                return null;
            }
        }

        return null;
    }

    /// <summary>
    ///     Picks a running-total name that no member of the enclosing member declares and that no
    ///     symbol in scope shares. The bound comparison in the analyzer accepts a name that
    ///     contains the word total.
    /// </summary>
    private static string? PickTotalName(StatementSyntax loop, SemanticModel semanticModel)
    {
        var taken = CollectNames(loop);

        foreach (var candidate in TotalNameCandidates)
        {
            if (!taken.Contains(candidate) && semanticModel.LookupSymbols(loop.SpanStart, name: candidate).IsEmpty)
            {
                return candidate;
            }
        }

        return null;
    }

    private static HashSet<string> CollectNames(SyntaxNode loop)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var ancestor in loop.AncestorsAndSelf())
        {
            if (ancestor is not (MemberDeclarationSyntax or LocalFunctionStatementSyntax))
            {
                continue;
            }

            foreach (var node in ancestor.DescendantNodes())
            {
                if (node is VariableDeclaratorSyntax declarator)
                {
                    taken.Add(declarator.Identifier.ValueText);
                }
                else if (node is ParameterSyntax parameter)
                {
                    taken.Add(parameter.Identifier.ValueText);
                }
                else if (node is LocalFunctionStatementSyntax function)
                {
                    taken.Add(function.Identifier.ValueText);
                }
            }

            break;
        }

        return taken;
    }

    private static int ReadCap(Document document, SyntaxTree syntaxTree)
    {
        var options = document.Project.AnalyzerOptions.AnalyzerConfigOptionsProvider.GetOptions(syntaxTree);

        return options.TryGetValue(MaxOutputBytesOptionKey, out var rawValue)
               && int.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var capacity)
               && capacity > 0
            ? capacity
            : DefaultMaxOutputBytes;
    }

    private static string FormatCap(int capacity)
    {
        return capacity.ToString("N0", CultureInfo.InvariantCulture).Replace(',', '_');
    }

    private static async Task<Document> RewriteAsync(
        Document document,
        BlockSyntax block,
        StatementSyntax loop,
        ImmutableList<WriteTarget> writes,
        string totalName,
        string capText,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var newLoop = InsertBounds(loop, writes, totalName, capText);
        var declaration = CreateDeclaration(totalName, loop.GetLeadingTrivia());

        var statements = new List<StatementSyntax>(block.Statements.Count + 1);
        foreach (var child in block.Statements)
        {
            if (!ReferenceEquals(child, loop))
            {
                statements.Add(child);
                continue;
            }

            statements.Add(declaration);
            statements.Add(newLoop);
        }

        var replaced = root.ReplaceNode(block, block.WithStatements(SyntaxFactory.List(statements)));
        if (replaced is null)
        {
            return document;
        }

        var newRoot = UsingDirectives.AddIfMissing(replaced, "System");

        return document.WithSyntaxRoot(newRoot);
    }

    private static StatementSyntax InsertBounds(
        StatementSyntax loop,
        ImmutableList<WriteTarget> writes,
        string totalName,
        string capText)
    {
        var trackedLoop = loop.TrackNodes(writes.Select(static write => write.WriteStatement));

        foreach (var write in writes)
        {
            if (trackedLoop.GetCurrentNode(write.WriteStatement) is not { } current)
            {
                continue;
            }

            var bounds = new SyntaxNode[]
            {
                current,
                CreateStatement($"{totalName} += {write.CountArgumentText};", write.WriteStatement),
                CreateStatement(
                    $"{ThrowIfShortName}.{ThrowIfMemberName}({totalName}, {capText});", write.WriteStatement)
            };
            trackedLoop = trackedLoop.ReplaceNode(current, bounds);
        }

        return trackedLoop;
    }

    private static string ThrowIfShortName => ThrowIfTypeName.Substring("System.".Length);

    /// <summary>
    ///     Builds one statement from text. The statement takes the indentation of the anchor
    ///     statement and a line feed, so it lands on its own line.
    /// </summary>
    private static StatementSyntax CreateStatement(string text, StatementSyntax anchor)
    {
        return SyntaxFactory.ParseStatement(text)
            .WithLeadingTrivia(FixSyntax.TrailingWhitespace(anchor.GetLeadingTrivia()))
            .WithTrailingTrivia(SyntaxFactory.LineFeed)
            .WithAdditionalAnnotations(Formatter.Annotation);
    }

    private static StatementSyntax CreateDeclaration(string totalName, SyntaxTriviaList loopLeadingTrivia)
    {
        return SyntaxFactory.ParseStatement($"var {totalName} = 0;")
            .WithLeadingTrivia(FixSyntax.TrailingWhitespace(loopLeadingTrivia))
            .WithTrailingTrivia(SyntaxFactory.LineFeed)
            .WithAdditionalAnnotations(Formatter.Annotation);
    }

    /// <summary>
    ///     One MemoryStream write statement with the count text the total adds.
    /// </summary>
    private readonly struct WriteTarget : IEquatable<WriteTarget>
    {
        internal WriteTarget(ExpressionStatementSyntax statement, string countArgumentText)
        {
            WriteStatement = statement;
            CountArgumentText = countArgumentText;
        }

        /// <summary>
        ///     The expression statement that carries the write.
        /// </summary>
        internal ExpressionStatementSyntax WriteStatement { get; }

        /// <summary>
        ///     The identifier or literal text of the count argument.
        /// </summary>
        internal string CountArgumentText { get; }

        public bool Equals(WriteTarget other)
        {
            return EqualityComparer<ExpressionStatementSyntax>.Default.Equals(WriteStatement, other.WriteStatement)
                && string.Equals(CountArgumentText, other.CountArgumentText, StringComparison.Ordinal);
        }

        public override bool Equals([NotNullWhen(true)] object? obj)
        {
            return obj is WriteTarget other && Equals(other);
        }

        public override int GetHashCode()
        {
            return (WriteStatement.GetHashCode() * 397) ^ StringComparer.Ordinal.GetHashCode(CountArgumentText);
        }

        public override string ToString()
        {
            return WriteStatement.ToString() ?? string.Empty;
        }
    }
}
