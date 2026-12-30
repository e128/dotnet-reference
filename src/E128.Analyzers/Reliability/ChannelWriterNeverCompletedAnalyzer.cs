using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128466: Reports a local channel that one method writes and drains in a loop, while no
///     code completes its writer. A single read, a cancellation argument, or a loop with an early exit stays silent.
/// </summary>
/// <remarks>
///     The local must come from a <c lang="csharp">Channel</c> factory, and every use must go through its
///     <c lang="csharp">Writer</c> or <c lang="csharp">Reader</c> member. A channel or writer that is
///     returned, passed, copied, or reached through a conditional access can be completed elsewhere, so
///     the rule stays silent. A <c lang="csharp">Complete</c> or <c lang="csharp">TryComplete</c> call
///     anywhere in the scope, including a lambda, counts as completion. No code fix: the completion point
///     belongs to the producer.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ChannelWriterNeverCompletedAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128466";

    private const string ChannelMetadataName = "System.Threading.Channels.Channel";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Channel writer is never completed",
        "Channel '{0}' is written and read here, but nothing completes its writer, so the reader waits forever: call 'Writer.Complete' when the producer finishes",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A reader that waits on ReadAllAsync or WaitToReadAsync finishes only after the writer completes. " +
        "Call Writer.Complete or Writer.TryComplete on every producer exit path, usually in a finally block.");

    private static readonly ImmutableHashSet<string> CompletionNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Complete",
        "TryComplete");

    private static readonly ImmutableHashSet<string> WriteNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "TryWrite",
        "WriteAsync");

    private enum ChannelUse
    {
        Other = 0,
        Escape = 1,
        Complete = 2,
        Write = 3,
        Wait = 4
    }

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(static start =>
        {
            var channelTypes = MetadataTypes.Find(start.Compilation, ChannelMetadataName);
            if (channelTypes.IsEmpty)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => Analyze(nodeContext, channelTypes),
                SyntaxKind.VariableDeclarator);
        });
    }

    private static void Analyze(SyntaxNodeAnalysisContext context, ImmutableArray<INamedTypeSymbol> channelTypes)
    {
        var declarator = (VariableDeclaratorSyntax)context.Node;
        if (declarator is not { Initializer.Value: InvocationExpressionSyntax creation, Parent.Parent: LocalDeclarationStatementSyntax statement }
            || context.SemanticModel.GetSymbolInfo(creation, context.CancellationToken).Symbol is not IMethodSymbol method
            || !method.Name.StartsWith("Create", StringComparison.Ordinal)
            || !MetadataTypes.Contains(channelTypes, method.ContainingType)
            || context.SemanticModel.GetDeclaredSymbol(declarator, context.CancellationToken) is not ILocalSymbol local)
        {
            return;
        }

        var scope = statement.Parent is GlobalStatementSyntax global ? global.Parent : statement.Parent;
        if (scope is null || !WritesAndWaitsWithoutCompletion(context, scope, local))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, declarator.Identifier.GetLocation(), local.Name));
    }

    private static bool WritesAndWaitsWithoutCompletion(SyntaxNodeAnalysisContext context, SyntaxNode scope, ILocalSymbol local)
    {
        var written = false;
        var waited = false;
        foreach (var identifier in scope.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (!string.Equals(identifier.Identifier.ValueText, local.Name, StringComparison.Ordinal)
                || !SymbolEqualityComparer.Default.Equals(
                    context.SemanticModel.GetSymbolInfo(identifier, context.CancellationToken).Symbol,
                    local))
            {
                continue;
            }

            var use = Classify(identifier);
            if (use is ChannelUse.Escape or ChannelUse.Complete)
            {
                return false;
            }

            written |= use is ChannelUse.Write;
            waited |= use is ChannelUse.Wait;
        }

        return written && waited;
    }

    private static ChannelUse Classify(IdentifierNameSyntax identifier)
    {
        if (identifier.Parent is not MemberAccessExpressionSyntax channelAccess
            || !ReferenceEquals(channelAccess.Expression, identifier))
        {
            return ChannelUse.Escape;
        }

        var part = channelAccess.Name.Identifier.ValueText;
        var call = InvokedMember(channelAccess);
        if (string.Equals(part, "Writer", StringComparison.Ordinal))
        {
            return call is null ? ChannelUse.Escape : ClassifyWriterCall(call);
        }

        return string.Equals(part, "Reader", StringComparison.Ordinal)
               && FindDrainBody(channelAccess, call) is { } body
               && !HasEarlyExit(body)
            ? ChannelUse.Wait
            : ChannelUse.Other;
    }

    private static bool HasEarlyExit(StatementSyntax body)
    {
        return SyntaxBoundary.DescendantsOutsideNestedFunctions(body, includeSelf: true).Any(static node =>
            node is BreakStatementSyntax or ReturnStatementSyntax or GotoStatementSyntax or ThrowStatementSyntax);
    }

    private static StatementSyntax? FindDrainBody(MemberAccessExpressionSyntax reader, string? call)
    {
        if (reader.Parent?.Parent is not InvocationExpressionSyntax { ArgumentList.Arguments.Count: 0 } invocation)
        {
            return null;
        }

        if (string.Equals(call, "ReadAllAsync", StringComparison.Ordinal)
            && invocation.Parent is CommonForEachStatementSyntax loop
            && loop.AwaitKeyword.IsKind(SyntaxKind.AwaitKeyword)
            && loop.Expression == invocation)
        {
            return loop.Statement;
        }

        return string.Equals(call, "WaitToReadAsync", StringComparison.Ordinal)
               && invocation.Parent is AwaitExpressionSyntax { Parent: WhileStatementSyntax conditionLoop } awaitExpression
               && conditionLoop.Condition == awaitExpression
            ? conditionLoop.Statement
            : null;
    }

    private static ChannelUse ClassifyWriterCall(string call)
    {
        if (CompletionNames.Contains(call))
        {
            return ChannelUse.Complete;
        }

        return WriteNames.Contains(call) ? ChannelUse.Write : ChannelUse.Other;
    }

    private static string? InvokedMember(MemberAccessExpressionSyntax partAccess)
    {
        return partAccess.Parent is MemberAccessExpressionSyntax memberAccess
               && ReferenceEquals(memberAccess.Expression, partAccess)
               && memberAccess.Parent is InvocationExpressionSyntax invocation
               && ReferenceEquals(invocation.Expression, memberAccess)
            ? memberAccess.Name.Identifier.ValueText
            : null;
    }
}
