using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128322: Flags a <c lang="csharp">JoinableTaskContext</c> creation whose
///     <c lang="csharp">SynchronizationContext</c> argument is an explicit null, or is omitted while
///     the call passes another argument. E128-owned equivalent of VSTHRD115 from
///     Microsoft.VisualStudio.Threading.Analyzers 18.12.1.
/// </summary>
/// <remarks>
///     The constructor replaces a null synchronization context with
///     <c lang="csharp">SynchronizationContext.Current</c>, so a null argument does not mean "no
///     main thread". The rule stays silent on a call with no argument, which keeps the report
///     narrower than the documented shape. It matches the exact
///     <c lang="csharp">Microsoft.VisualStudio.Threading.JoinableTaskContext</c> constructor and
///     skips a derived type.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class JoinableTaskContextNullSyncContextAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128322";

    internal const string JoinableTaskContextMetadataName = "Microsoft.VisualStudio.Threading.JoinableTaskContext";

    internal const string SynchronizationContextMetadataName = "System.Threading.SynchronizationContext";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Avoid creating a JoinableTaskContext with a null SynchronizationContext",
        "This JoinableTaskContext receives a null SynchronizationContext, which the constructor replaces with SynchronizationContext.Current. Pass the context or call CreateNoOpContext.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A null argument does not mean there is no main thread. When a synchronization context exists on the creating thread, the instance behaves as if a main thread is present.");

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
            if (!SyntaxTokenScan.ContainsAny(start.Compilation, ["JoinableTaskContext"], start.CancellationToken))
            {
                return;
            }

            var contextTypes = MetadataTypes.Find(start.Compilation, JoinableTaskContextMetadataName);
            var syncTypes = MetadataTypes.Find(start.Compilation, SynchronizationContextMetadataName);
            if (contextTypes.IsEmpty || syncTypes.IsEmpty)
            {
                return;
            }

            start.RegisterOperationAction(
                operationContext => AnalyzeCreation(operationContext, contextTypes, syncTypes),
                OperationKind.ObjectCreation);
        });
    }

    internal static IParameterSymbol? FindSynchronizationContextParameter(
        IMethodSymbol constructor,
        ImmutableArray<INamedTypeSymbol> syncTypes)
    {
        return constructor.Parameters.FirstOrDefault(parameter => MetadataTypes.Contains(syncTypes, parameter.Type));
    }

    internal static bool IsNullConstant(IOperation operation)
    {
        var current = UnwrapImplicit(operation);
        return current.ConstantValue.HasValue && current.ConstantValue.Value is null;
    }

    internal static IOperation UnwrapImplicit(IOperation operation)
    {
        var current = operation;
        while (current is IConversionOperation { IsImplicit: true } conversion)
        {
            current = conversion.Operand;
        }

        return current;
    }

    private static void AnalyzeCreation(
        OperationAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> contextTypes,
        ImmutableArray<INamedTypeSymbol> syncTypes)
    {
        var creation = (IObjectCreationOperation)context.Operation;
        if (creation.Constructor is not { } constructor
            || !MetadataTypes.Contains(contextTypes, constructor.ContainingType)
            || FindSynchronizationContextParameter(constructor, syncTypes) is not { } syncParameter
            || creation.Arguments.FirstOrDefault(argument => SymbolEqualityComparer.Default.Equals(argument.Parameter, syncParameter))
                is not { } syncArgument)
        {
            return;
        }

        if (syncArgument.ArgumentKind is ArgumentKind.DefaultValue)
        {
            if (creation.Arguments.Any(static argument => argument.ArgumentKind is not ArgumentKind.DefaultValue)
                && syncParameter.HasExplicitDefaultValue
                && syncParameter.ExplicitDefaultValue is null)
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, creation.Syntax.GetLocation()));
            }

            return;
        }

        if (!IsNullConstant(syncArgument.Value))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, UnwrapImplicit(syncArgument.Value).Syntax.GetLocation()));
    }
}
