using System;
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

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ProcessOutputValidatorCodeFixProvider))]
[Shared]
public sealed class ProcessOutputValidatorCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [ProcessOutputValidatorAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not InvocationExpressionSyntax readCall
            || readCall.ArgumentList.Arguments.FirstOrDefault()?.Expression is not { } pathArg)
        {
            return Task.CompletedTask;
        }

        var waitStatement = FindPrecedingWaitStatement(readCall);
        if (waitStatement is null)
        {
            return Task.CompletedTask;
        }

        var pathText = pathArg.ToString();
        var receiverText = pathArg is MemberAccessExpressionSyntax access
            && string.Equals(access.Name.Identifier.ValueText, "FullName", StringComparison.Ordinal)
            ? access.Expression.ToString()
            : null;

        CodeFixRegistration.Register(context, diagnostic, "Verify output file exists before use", nameof(ProcessOutputValidatorCodeFixProvider), ct => InsertGuardAsync(context.Document, waitStatement, pathText, receiverText, ct));

        return Task.CompletedTask;
    }

    private static StatementSyntax? FindPrecedingWaitStatement(InvocationExpressionSyntax readCall)
    {
        var block = readCall.FirstAncestorOrSelf<BlockSyntax>();
        if (block is null)
        {
            return null;
        }

        StatementSyntax? lastWait = null;
        static bool HasWaitCall(StatementSyntax statement)
        {
            foreach (var invocation in statement.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (invocation.Expression is MemberAccessExpressionSyntax memberAccess
                    && (string.Equals(memberAccess.Name.Identifier.ValueText, "WaitForExit", StringComparison.Ordinal)
                        || string.Equals(memberAccess.Name.Identifier.ValueText, "WaitForExitAsync", StringComparison.Ordinal)))
                {
                    return true;
                }
            }

            return false;
        }

        foreach (var statement in block.Statements)
        {
            if (statement.SpanStart >= readCall.SpanStart)
            {
                break;
            }

            var hasWait = HasWaitCall(statement);

            if (hasWait)
            {
                lastWait = statement;
            }
        }

        return lastWait;
    }

    private static StatementSyntax BuildGuard(string pathText, string? receiverText)
    {
        var guard = receiverText is not null
            ? $"if (!{receiverText}.Exists) throw new InvalidOperationException($\"Expected output file not created: {{{pathText}}}\");"
            : $"if (!File.Exists({pathText})) throw new InvalidOperationException($\"Expected output file not created: {{{pathText}}}\");";

        return SyntaxFactory.ParseStatement(guard);
    }

    private static async Task<Document> InsertGuardAsync(
        Document document,
        StatementSyntax waitStatement,
        string pathText,
        string? receiverText,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var guard = BuildGuard(pathText, receiverText)
            .WithLeadingTrivia(waitStatement.GetLeadingTrivia())
            .WithTrailingTrivia(SyntaxFactory.ElasticLineFeed)
            .WithAdditionalAnnotations(Formatter.Annotation);

        var newRoot = root.InsertNodesAfter(waitStatement, [guard]);
        newRoot = UsingDirectives.AddIfMissing(newRoot, "System");
        if (receiverText is null)
        {
            newRoot = UsingDirectives.AddIfMissing(newRoot, "System.IO");
        }

        return document.WithSyntaxRoot(newRoot);
    }
}
