using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128337: A timer is created outside a TimeProvider. Ported from Meridian.Analyzer
///     MER0010.
/// </summary>
/// <remarks>
///     A raw timer reads the system clock. A test cannot control it, and the elapsed time
///     is not reproducible. TimeProvider.CreateTimer gives the test a clock it can advance.
///     This port covers the timer construction only. Clock reads are E128003.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TimerOutsideTimeProviderAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128337";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Timer created outside a TimeProvider",
        "Create the timer from TimeProvider so a test can control time",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "TimeProvider.CreateTimer gives a test a clock it can advance.");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <inheritdoc />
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
            var timerType = start.Compilation.GetTypeByMetadataName("System.Threading.Timer");
            if (timerType is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeCreation(nodeContext, timerType),
                SyntaxKind.ObjectCreationExpression);
        });
    }

    private static void AnalyzeCreation(SyntaxNodeAnalysisContext context, INamedTypeSymbol timerType)
    {
        var creation = (ObjectCreationExpressionSyntax)context.Node;
        if (context.SemanticModel.GetTypeInfo(creation, context.CancellationToken).Type is not INamedTypeSymbol created
            || !SymbolEqualityComparer.Default.Equals(created, timerType))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, creation.GetLocation()));
    }
}
