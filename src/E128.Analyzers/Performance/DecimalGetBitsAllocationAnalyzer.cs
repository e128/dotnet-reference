using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Performance;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DecimalGetBitsAllocationAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128403";

    internal const string DecimalMetadataName = "System.Decimal";

    internal const string SpanMetadataName = "System.Span`1";

    private const int SpanOverloadParameterCount = 2;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "decimal.GetBits allocates an int array",
        "decimal.GetBits returns a new int[4] on each call; use the Span<int> overload with stackalloc",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "The one-argument decimal.GetBits overload allocates an int[4] array for every call. " +
        "The Span<int> overload writes into a caller buffer.");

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
            var decimalType = start.Compilation.GetTypeByMetadataName(DecimalMetadataName);
            if (!HasSpanOverload(start.Compilation, decimalType))
            {
                return;
            }

            start.RegisterOperationAction(
                operationContext => Analyze(operationContext, decimalType),
                OperationKind.Invocation);
        });
    }

    internal static bool HasSpanOverload(Compilation compilation, INamedTypeSymbol? decimalType)
    {
        var spanType = compilation.GetTypeByMetadataName(SpanMetadataName);
        if (decimalType is null || spanType is null)
        {
            return false;
        }

        foreach (var method in decimalType.GetMembers("GetBits").OfType<IMethodSymbol>())
        {
            if (method.Parameters.Length is SpanOverloadParameterCount
                && method.Parameters[0].Type.SpecialType is SpecialType.System_Decimal
                && method.Parameters[1].Type is INamedTypeSymbol span
                && SymbolEqualityComparer.Default.Equals(span.OriginalDefinition, spanType)
                && span.TypeArguments.Length is 1
                && span.TypeArguments[0].SpecialType is SpecialType.System_Int32)
            {
                return true;
            }
        }

        return false;
    }

    internal static bool IsAllocatingGetBits(IInvocationOperation invocation, INamedTypeSymbol? decimalType)
    {
        return decimalType is not null
               && invocation.TargetMethod.IsStatic
               && string.Equals(invocation.TargetMethod.Name, "GetBits", StringComparison.Ordinal)
               && SymbolEqualityComparer.Default.Equals(invocation.TargetMethod.ContainingType, decimalType)
               && invocation.TargetMethod.Parameters.Length is 1;
    }

    private static void Analyze(OperationAnalysisContext context, INamedTypeSymbol? decimalType)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (!IsAllocatingGetBits(invocation, decimalType))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.Syntax.GetLocation()));
    }
}
