using System;
using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace E128.Analyzers.Security;

/// <summary>
///     Code fix for E128147: replaces a parameterless <c lang="csharp">RNGCryptoServiceProvider</c>
///     construction with <c lang="csharp">RandomNumberGenerator.Create()</c>.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(RngServiceProviderCodeFixProvider))]
[Shared]
public sealed class RngServiceProviderCodeFixProvider : E128CodeFixProviderBase
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        [FipsDeprecatedRngAnalyzer.DiagnosticId];

    protected override Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];

        if (root.FindNode(diagnostic.Location.SourceSpan) is not ObjectCreationExpressionSyntax creation
            || creation.ArgumentList is { Arguments.Count: > 0 }
            || !IsVarDeclaration(creation))
        {
            return Task.CompletedTask;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Use RandomNumberGenerator.Create()",
            nameof(RngServiceProviderCodeFixProvider),
            ct => ReplaceAsync(context.Document, creation, ct));

        return Task.CompletedTask;
    }

    private static bool IsVarDeclaration(ObjectCreationExpressionSyntax creation)
    {
        return creation.Parent is EqualsValueClauseSyntax
        {
            Parent: VariableDeclaratorSyntax
            {
                Parent: VariableDeclarationSyntax { Type: IdentifierNameSyntax type }
            }
        }
        && string.Equals(type.Identifier.ValueText, "var", StringComparison.Ordinal);
    }

    private static async Task<Document> ReplaceAsync(
        Document document,
        ObjectCreationExpressionSyntax creation,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var replacement = SyntaxFactory
            .ParseExpression("RandomNumberGenerator.Create()")
            .WithTriviaFrom(creation)
            .WithAdditionalAnnotations(Formatter.Annotation);

        var newRoot = UsingDirectives.AddIfMissing(
            root.ReplaceNode(creation, replacement),
            "System.Security.Cryptography");

        return document.WithSyntaxRoot(newRoot);
    }
}
