using System;
using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Security;

/// <summary>
///     Code fix for E128146: deletes the constant-true <c lang="csharp">AppContext.SetSwitch</c> statement
///     for the weak TLS switches. Protocol literals and weak-bit casts keep their code, because the
///     correct protocol value is a caller decision.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(WeakTlsSwitchCodeFixProvider))]
[Shared]
public sealed class WeakTlsSwitchCodeFixProvider : E128CodeFixProviderBase
{
    private const string StrongCryptoSwitch = "Switch.System.Net.DontEnableSchUseStrongCrypto";

    private const string SystemDefaultSwitch = "Switch.System.Net.DontEnableSystemDefaultTlsVersions";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        [FipsTlsVersionAnalyzer.DiagnosticId];

    protected override async Task RegisterFixesAsync(CodeFixContext context, SyntaxNode root)
    {
        var diagnostic = context.Diagnostics[0];

        if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is not InvocationExpressionSyntax invocation)
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel?.GetOperation(invocation, context.CancellationToken) is not IInvocationOperation operation
            || !IsWeakSwitch(operation)
            || invocation.Parent is not ExpressionStatementSyntax { } statement
            || !CertificateValidationBypassCodeFixProvider.CanRemoveStatement(statement))
        {
            return;
        }

        CodeFixRegistration.Register(
            context,
            diagnostic,
            "Remove the weak TLS switch",
            nameof(WeakTlsSwitchCodeFixProvider),
            ct => RemoveStatementAsync(context.Document, statement, ct));
    }

    private static bool IsWeakSwitch(IInvocationOperation operation)
    {
        var method = operation.TargetMethod;

        if (!string.Equals(method.Name, "SetSwitch", StringComparison.Ordinal)
            || !FipsSymbolHelpers.IsType(method.ContainingType, "AppContext", "System"))
        {
            return false;
        }

        return FipsSymbolHelpers.TryGetResolvedConstant<string>(FipsSymbolHelpers.ArgumentAt(operation.Arguments, 0)?.Value, out var name)
               && IsWeakSwitchName(name)
               && FipsSymbolHelpers.TryGetResolvedConstant<bool>(FipsSymbolHelpers.ArgumentAt(operation.Arguments, 1)?.Value, out var enabled)
               && enabled;
    }

    private static bool IsWeakSwitchName(string name)
    {
        return string.Equals(name, StrongCryptoSwitch, StringComparison.Ordinal)
               || string.Equals(name, SystemDefaultSwitch, StringComparison.Ordinal);
    }

    private static async Task<Document> RemoveStatementAsync(
        Document document,
        ExpressionStatementSyntax statement,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var newRoot = root.RemoveNode(statement, SyntaxRemoveOptions.KeepNoTrivia);

        return newRoot is null ? document : document.WithSyntaxRoot(newRoot);
    }
}
