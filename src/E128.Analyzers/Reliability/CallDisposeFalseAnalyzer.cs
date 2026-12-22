using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CallDisposeFalseAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128390";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Call Dispose(false)",
        "Pass false to Dispose(bool) from the finalizer, because managed objects may already be finalized",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A finalizer runs on the finalizer thread in no set order, so it passes false to Dispose(bool) and releases only unmanaged resources.");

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

            start.RegisterOperationAction(static operationContext =>
            {
                var call = (IInvocationOperation)operationContext.Operation;
                if (operationContext.ContainingSymbol is not IMethodSymbol
                    {
                        MethodKind: MethodKind.Destructor,
                        ContainingType.IsSealed: true,
                    } method)
                {
                    return;
                }

                if (!DisposalSymbols.CallsOwnDisposeBool(call, method.ContainingType)
                    || call.Arguments[0].Value.ConstantValue is not { HasValue: true, Value: true })
                {
                    return;
                }

                operationContext.ReportDiagnostic(Diagnostic.Create(Rule, call.Arguments[0].Syntax.GetLocation()));
            }, OperationKind.Invocation);
        });
    }
}
