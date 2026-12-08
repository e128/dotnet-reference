using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128325: Flags an <c lang="csharp">async</c> method or local function whose only await ends the
///     body and returns a task of the declared return type. E128-owned equivalent of VSTHRD202 from
///     Microsoft.VisualStudio.Threading.Analyzers 18.12.1. RCS1174 also reports redundant async and
///     await.
/// </summary>
/// <remarks>
///     The rule reports the <c lang="csharp">async</c> modifier. It recognizes
///     <c lang="csharp">ConfigureAwait(bool)</c> and <c lang="csharp">ConfigureAwaitRunInline()</c> on
///     the awaited task. It stays silent on a lambda, on a second await, on an early
///     <c lang="csharp">return</c>, on a <c lang="csharp">try</c> or <c lang="csharp">using</c>
///     scope, and on a return type other than <c lang="csharp">Task</c> or
///     <c lang="csharp">Task&lt;T&gt;</c>. The code fix applies when the await is the only statement.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnnecessaryAsyncStateMachineAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128325";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Remove unnecessary async state machine",
        "The only await of this member ends the body. Return the task directly and remove 'async'.",
        "E128-Reliability",
        DiagnosticSeverity.Info,
        true,
        "Returning the awaited task directly avoids a state machine allocation. The change makes synchronous exceptions and task identity observable to the caller.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.MethodDeclaration, SyntaxKind.LocalFunctionStatement);
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        if (UnnecessaryAsyncStateMachineShape.TryMatch(context.SemanticModel, context.Node, context.CancellationToken) is not { } match)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, match.AsyncToken.GetLocation()));
    }
}
