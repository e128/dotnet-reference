using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128314: Flags <c lang="csharp">Task.ContinueWith</c> and <c lang="csharp">Task.Factory.StartNew</c>
///     overloads that take no <c lang="csharp">TaskScheduler</c>. Both then use
///     <c lang="csharp">TaskScheduler.Current</c>, which the caller decides at run time.
///     Parity with Microsoft.VisualStudio.Threading.Analyzers 18.12.1 VSTHRD105. CA2008 reports a
///     superset, because it also reports StartNew on a private TaskFactory.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ImplicitTaskSchedulerCurrentAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128314";

    private const string TasksNamespace = "System.Threading.Tasks";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Avoid method overloads that assume TaskScheduler.Current",
        "'{0}' takes no TaskScheduler, so it uses TaskScheduler.Current. Pass TaskScheduler.Default or another scheduler explicitly.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "TaskScheduler.Current is the scheduler of the code that is running now. Most code runs outside a scheduler, " +
        "where Current is the thread pool, so callers assume StartNew and ContinueWith use the thread pool. When the " +
        "caller runs on a scheduler for the main thread, the new work runs there and can deadlock or freeze the UI.");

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
        if (invocation.Expression is not MemberAccessExpressionSyntax access
            || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
                is not IMethodSymbol method
            || HasTaskScheduler(method))
        {
            return;
        }

        if (!IsImplicitSchedulerCall(method, access, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, access.Name.GetLocation(), method.Name));
    }

    private static bool IsImplicitSchedulerCall(
        IMethodSymbol method,
        MemberAccessExpressionSyntax access,
        SyntaxNodeAnalysisContext context)
    {
        var isContinueWith = string.Equals(method.Name, "ContinueWith", StringComparison.Ordinal)
                             && TypeSymbols.IsNamed(method.ContainingType?.OriginalDefinition, "Task", TasksNamespace);
        var isFactoryStartNew = string.Equals(method.Name, "StartNew", StringComparison.Ordinal)
                                && TypeSymbols.IsNamed(
                                    method.ContainingType?.OriginalDefinition,
                                    "TaskFactory",
                                    TasksNamespace)
                                && IsTaskFactoryProperty(access.Expression, context);
        return isContinueWith || isFactoryStartNew;
    }

    private static bool HasTaskScheduler(IMethodSymbol method)
    {
        return method.Parameters.Any(static parameter =>
            TypeSymbols.IsNamed(parameter.Type, "TaskScheduler", TasksNamespace));
    }

    private static bool IsTaskFactoryProperty(ExpressionSyntax receiver, SyntaxNodeAnalysisContext context)
    {
        return context.SemanticModel.GetSymbolInfo(receiver, context.CancellationToken).Symbol
            is IPropertySymbol { IsStatic: true } property
               && string.Equals(property.Name, "Factory", StringComparison.Ordinal)
               && TypeSymbols.IsNamed(property.ContainingType?.OriginalDefinition, "Task", TasksNamespace);
    }
}
