using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CallDisposeTrueAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128389";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Call Dispose(true)",
        "Pass true to Dispose(bool) from Dispose(), because false skips the release of managed resources",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "The Dispose() method runs on an explicit call, so it passes true to Dispose(bool) to release managed and unmanaged resources.");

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
            if (!SyntaxTokenScan.ContainsAny(start.Compilation, ["Dispose"], start.CancellationToken))
            {
                return;
            }

            var symbols = DisposalSymbols.Create(start.Compilation);
            if (symbols?.DisposeMethod is null)
            {
                return;
            }

            start.RegisterOperationAction(
                operationContext => AnalyzeCall(operationContext, symbols),
                OperationKind.Invocation);
        });
    }

    private static void AnalyzeCall(OperationAnalysisContext context, DisposalSymbols symbols)
    {
        var call = (IInvocationOperation)context.Operation;
        if (context.ContainingSymbol is not IMethodSymbol { ContainingType: { } type } method)
        {
            return;
        }

        if (!type.IsSealed && call.TargetMethod is not { IsVirtual: false, IsAbstract: false, IsOverride: false })
        {
            return;
        }

        if (!DisposalSymbols.CallsOwnDisposeBool(call, type)
            || call.Arguments[0].Value.ConstantValue is not { HasValue: true, Value: false }
            || !symbols.ImplementsDispose(method, type))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, call.Arguments[0].Syntax.GetLocation()));
    }
}
