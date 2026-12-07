using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128297: Flags a System.CommandLine action bound to a Task delegate that discards a
///     Task of a result type, so the process exit code stays 0.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CommandActionDiscardsExitCodeAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128297";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Command action discards the exit code",
        "The SetAction overload returns Task, so the awaited exit code is discarded. Return the value and use the Task<int> overload.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "System.CommandLine binds the action to a Task delegate unless the lambda returns Task<int>. " +
        "A discarded result makes a failed command report exit code 0.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (!CommandSetAction.IsSetAction(
                invocation,
                context.SemanticModel,
                context.CancellationToken,
                out var method)
            || method is null
            || !CommandSetAction.TakesNonGenericTask(method)
            || CommandSetAction.FindAnonymousFunction(invocation) is not { } anonymous
            || !AnonymousFunctions.HasAsyncModifier(anonymous))
        {
            return;
        }

        foreach (var discarded in TaskDelegateConversions.FindDiscardedTaskResults(
                     anonymous,
                     context.SemanticModel,
                     context.CancellationToken))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, discarded.GetLocation()));
        }
    }
}
