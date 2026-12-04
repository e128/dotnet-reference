using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace E128.Analyzers.Security;

/// <summary>
///     Code fix for E128150: maps a SHA-3 type or hash name to its SHA-2 counterpart. A SHAKE or
///     KMAC name has no counterpart, so the provider registers no action for it.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(Sha3FamilyCodeFixProvider))]
[Shared]
public sealed class Sha3FamilyCodeFixProvider : E128CodeFixProviderBase
{
    private static readonly ImmutableDictionary<string, string> ReplacementMap =
        ImmutableDictionary.CreateRange(StringComparer.Ordinal, new[]
        {
            new KeyValuePair<string, string>("SHA3_256", "SHA256"),
            new KeyValuePair<string, string>("SHA3_384", "SHA384"),
            new KeyValuePair<string, string>("SHA3_512", "SHA512"),
            new KeyValuePair<string, string>("SHA3-256", "SHA256"),
            new KeyValuePair<string, string>("SHA3-384", "SHA384"),
            new KeyValuePair<string, string>("SHA3-512", "SHA512"),
            new KeyValuePair<string, string>("HMACSHA3_256", "HMACSHA256"),
            new KeyValuePair<string, string>("HMACSHA3_384", "HMACSHA384"),
            new KeyValuePair<string, string>("HMACSHA3_512", "HMACSHA512"),
            new KeyValuePair<string, string>("OaepSHA3_256", "OaepSHA256"),
            new KeyValuePair<string, string>("OaepSHA3_384", "OaepSHA384"),
            new KeyValuePair<string, string>("OaepSHA3_512", "OaepSHA512")
        });

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [FipsSha3Analyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan);
        var span = diagnostic.Location.SourceSpan;

        if (FindReplacement(node) is not { } replacement)
        {
            return Task.CompletedTask;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            $"Use {replacement}",
            nameof(Sha3FamilyCodeFixProvider),
            ct => ReplaceAsync(context.Document, span, ct));

        return Task.CompletedTask;
    }

    private static string? FindReplacement(SyntaxNode node)
    {
        foreach (var token in node.DescendantTokens())
        {
            if (TryMap(token, out var replacement))
            {
                return replacement;
            }
        }

        return null;
    }

    private static bool TryMap(SyntaxToken token, out string replacement)
    {
        if (token.IsKind(SyntaxKind.IdentifierToken) || token.IsKind(SyntaxKind.StringLiteralToken))
        {
            return ReplacementMap.TryGetValue(token.ValueText, out replacement!);
        }

        replacement = string.Empty;

        return false;
    }

    private static async Task<Document> ReplaceAsync(
        Document document,
        TextSpan span,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var node = root.FindNode(span);
        var tokens = new List<SyntaxToken>();
        foreach (var token in node.DescendantTokens())
        {
            if (TryMap(token, out _))
            {
                tokens.Add(token);
            }
        }

        if (tokens.Count is 0)
        {
            return document;
        }

        var newRoot = root.ReplaceTokens(tokens, static (original, _) => MapToken(original));
        return document.WithSyntaxRoot(newRoot);
    }

    private static SyntaxToken MapToken(SyntaxToken token)
    {
        _ = TryMap(token, out var replacement);

        if (token.IsKind(SyntaxKind.StringLiteralToken))
        {
            var text = token.Text.Replace(token.ValueText, replacement);
            return SyntaxFactory.ParseToken(text).WithTriviaFrom(token);
        }

        return SyntaxFactory.Identifier(replacement).WithTriviaFrom(token);
    }
}
