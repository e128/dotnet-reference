using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128371: A ToArray call copies a byte buffer before a method that has a
///     <c lang="csharp">ReadOnlySpan&lt;byte&gt;</c> overload.
/// </summary>
/// <remarks>
///     The covered methods are <c lang="csharp">SHA256.HashData</c>, <c lang="csharp">SHA512.HashData</c>,
///     <c lang="csharp">CryptographicOperations.FixedTimeEquals</c>, <c lang="csharp">Convert.ToBase64String</c>,
///     <c lang="csharp">Convert.ToHexString</c>, and <c lang="csharp">Encoding.GetString</c>.
///     The rule reports only when a span overload exists for the argument position, so the
///     caller can pass the span, memory span, or array without the copy.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ToArrayCopyToSpanOverloadAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128371";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "ToArray copy before a span overload",
        "ToArray copies the buffer before a span overload that needs no copy",
        "E128-Performance",
        DiagnosticSeverity.Info,
        true,
        "Pass the buffer directly. The span overload reads it without a copy.");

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
            if (start.Compilation.GetTypeByMetadataName("System.ReadOnlySpan`1") is not { } readOnlySpan
                || start.Compilation.GetTypeByMetadataName("System.ReadOnlyMemory`1") is not { } readOnlyMemory)
            {
                return;
            }

            var spanOfByte = readOnlySpan.Construct(start.Compilation.GetSpecialType(SpecialType.System_Byte));
            var tracker = new Targets(readOnlySpan, readOnlyMemory, spanOfByte);

            start.RegisterOperationAction(
                operationContext => Analyze(operationContext, tracker),
                OperationKind.Invocation);
        });
    }

    private static void Analyze(OperationAnalysisContext context, Targets targets)
    {
        var outer = (IInvocationOperation)context.Operation;
        if (!IsTargetMethod(outer.TargetMethod))
        {
            return;
        }

        foreach (var argument in outer.Arguments)
        {
            if (argument.Parameter is not { } parameter
                || UnwrapConversion(argument.Value) is not IInvocationOperation inner
                || !IsByteBufferToArray(inner, targets)
                || !HasSpanOverload(outer.TargetMethod, parameter.Ordinal, targets.SpanOfByte))
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(Rule, inner.Syntax.GetLocation()));
        }
    }

    private static IOperation UnwrapConversion(IOperation operation)
    {
        var current = operation;
        while (current is IConversionOperation { IsImplicit: true } conversion)
        {
            current = conversion.Operand;
        }

        return current;
    }

    private static bool IsTargetMethod(IMethodSymbol method)
    {
        var owner = method.ContainingType;
        var name = method.Name;

        return (string.Equals(name, "HashData", StringComparison.Ordinal)
                && (TypeSymbols.IsNamed(owner, "SHA256", "System.Security.Cryptography")
                    || TypeSymbols.IsNamed(owner, "SHA512", "System.Security.Cryptography")))
               || (string.Equals(name, "FixedTimeEquals", StringComparison.Ordinal)
                   && TypeSymbols.IsNamed(owner, "CryptographicOperations", "System.Security.Cryptography"))
               || ((string.Equals(name, "ToBase64String", StringComparison.Ordinal)
                    || string.Equals(name, "ToHexString", StringComparison.Ordinal))
                   && TypeSymbols.IsNamed(owner, "Convert", "System"))
               || (string.Equals(name, "GetString", StringComparison.Ordinal)
                   && TypeSymbols.IsNamed(owner, "Encoding", "System.Text"));
    }

    private static bool IsByteBufferToArray(IInvocationOperation inner, Targets targets)
    {
        var method = inner.TargetMethod;
        if (!string.Equals(method.Name, "ToArray", StringComparison.Ordinal))
        {
            return false;
        }

        if (inner.Instance is { } instance)
        {
            return instance.Type is INamedTypeSymbol named
                   && (TypeSymbols.MatchesOriginalDefinition(named, targets.ReadOnlySpan)
                       || TypeSymbols.MatchesOriginalDefinition(named, targets.ReadOnlyMemory))
                   && named.TypeArguments[0].SpecialType is SpecialType.System_Byte;
        }

        return method.IsExtensionMethod
               && TypeSymbols.IsNamed(method.ContainingType, "Enumerable", "System.Linq")
               && inner.Arguments.Length is 1
               && UnwrapConversion(inner.Arguments[0].Value).Type is IArrayTypeSymbol { Rank: 1 } array
               && array.ElementType.SpecialType is SpecialType.System_Byte;
    }

    private static bool HasSpanOverload(IMethodSymbol bound, int ordinal, INamedTypeSymbol spanOfByte)
    {
        if (ordinal >= bound.Parameters.Length)
        {
            return false;
        }

        if (SymbolEqualityComparer.Default.Equals(bound.Parameters[ordinal].Type, spanOfByte))
        {
            return true;
        }

        return bound.ContainingType
            .GetMembers(bound.Name)
            .OfType<IMethodSymbol>()
            .Any(candidate => IsSpanSibling(candidate, bound, ordinal, spanOfByte));
    }

    private static bool IsSpanSibling(
        IMethodSymbol candidate,
        IMethodSymbol bound,
        int ordinal,
        INamedTypeSymbol spanOfByte)
    {
        if (candidate.IsStatic != bound.IsStatic
            || candidate.Parameters.Length < bound.Parameters.Length
            || !SymbolEqualityComparer.Default.Equals(candidate.Parameters[ordinal].Type, spanOfByte))
        {
            return false;
        }

        for (var index = 0; index < bound.Parameters.Length; index++)
        {
            if (index != ordinal
                && !SymbolEqualityComparer.Default.Equals(candidate.Parameters[index].Type, bound.Parameters[index].Type))
            {
                return false;
            }
        }

        for (var index = bound.Parameters.Length; index < candidate.Parameters.Length; index++)
        {
            if (!candidate.Parameters[index].HasExplicitDefaultValue)
            {
                return false;
            }
        }

        return true;
    }

    private sealed class Targets
    {
        internal Targets(INamedTypeSymbol readOnlySpan, INamedTypeSymbol readOnlyMemory, INamedTypeSymbol spanOfByte)
        {
            ReadOnlySpan = readOnlySpan;
            ReadOnlyMemory = readOnlyMemory;
            SpanOfByte = spanOfByte;
        }

        internal INamedTypeSymbol ReadOnlySpan { get; }

        internal INamedTypeSymbol ReadOnlyMemory { get; }

        internal INamedTypeSymbol SpanOfByte { get; }
    }
}
