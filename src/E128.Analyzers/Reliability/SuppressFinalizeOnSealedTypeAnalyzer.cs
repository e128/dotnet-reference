using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SuppressFinalizeOnSealedTypeAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128391";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "SuppressFinalize on a sealed type",
        "Remove GC.SuppressFinalize(this), because neither this sealed type nor its base types declare a finalizer",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "GC.SuppressFinalize has no effect on an object whose type chain declares no finalizer, and a sealed type gains no derived finalizer.");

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
            if (!SyntaxTokenScan.ContainsAny(start.Compilation, ["SuppressFinalize"], start.CancellationToken))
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
        if (context.ContainingSymbol is not IMethodSymbol
            {
                ContainingType:
                {
                    TypeKind: TypeKind.Class,
                    IsSealed: true,
                } type,
            } method)
        {
            return;
        }

        if (!symbols.IsSuppressFinalize(call.TargetMethod)
            || call.Arguments.Length is not 1
            || !DisposalSymbols.IsThis(call.Arguments[0].Value)
            || !symbols.ImplementsDispose(method, type)
            || DisposalSymbols.HasFinalizerInChain(type))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, call.Syntax.GetLocation()));
    }
}
