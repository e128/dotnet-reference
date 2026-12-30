using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128461: Reports <c lang="csharp">PipeReader.AsStream()</c> passed inline to
///     <c lang="csharp">JsonSerializer.DeserializeAsync</c> or
///     <c lang="csharp">JsonSerializer.DeserializeAsyncEnumerable</c> when a
///     <c lang="csharp">PipeReader</c> overload with the same remaining parameters exists. The
///     stream adapter copies each segment into a stream buffer that the reader overload skips.
/// </summary>
/// <remarks>
///     A stream held in a local stays silent, because other code can own or dispose it. The rule
///     has no code fix: the developer confirms reader completion and cancellation.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PipeReaderStreamDeserializeAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128461";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Pass the PipeReader to JsonSerializer",
        "Pass the PipeReader to the {0} overload instead of wrapping it with AsStream()",
        "E128-Performance",
        DiagnosticSeverity.Info,
        true,
        "JsonSerializer has DeserializeAsync and DeserializeAsyncEnumerable overloads that read a " +
        "PipeReader directly. The AsStream() adapter adds a stream layer and a buffer copy.");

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
            if (!SyntaxTokenScan.ContainsAny(start.Compilation, ["AsStream"], start.CancellationToken))
            {
                return;
            }

            var serializerTypes = MetadataTypes.Find(start.Compilation, "System.Text.Json.JsonSerializer");
            var pipeReader = start.Compilation.GetTypeByMetadataName("System.IO.Pipelines.PipeReader");
            var stream = start.Compilation.GetTypeByMetadataName("System.IO.Stream");

            if (serializerTypes.IsEmpty || pipeReader is null || stream is null)
            {
                return;
            }

            start.RegisterOperationAction(
                operation => Analyze(operation, serializerTypes, pipeReader, stream),
                OperationKind.Invocation);
        });
    }

    private static void Analyze(
        OperationAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> serializerTypes,
        INamedTypeSymbol pipeReader,
        INamedTypeSymbol stream)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;

        if (!IsStreamDeserialize(method, serializerTypes, stream))
        {
            return;
        }

        foreach (var argument in invocation.Arguments)
        {
            if (argument.Parameter?.Ordinal is 0
                && IsAsStreamCall(argument.Value, pipeReader)
                && OverloadTwin.Exists(method, method.Name, pipeReader))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, argument.Value.Syntax.GetLocation(), method.Name));
            }
        }
    }

    private static bool IsStreamDeserialize(
        IMethodSymbol method,
        ImmutableArray<INamedTypeSymbol> serializerTypes,
        INamedTypeSymbol stream)
    {
        return (string.Equals(method.Name, "DeserializeAsync", StringComparison.Ordinal)
                || string.Equals(method.Name, "DeserializeAsyncEnumerable", StringComparison.Ordinal))
               && method.Parameters.Length is not 0
               && SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, stream)
               && MetadataTypes.Contains(serializerTypes, method.ContainingType);
    }

    private static bool IsAsStreamCall(IOperation value, INamedTypeSymbol pipeReader)
    {
        return value is IInvocationOperation asStream
               && string.Equals(asStream.TargetMethod.Name, "AsStream", StringComparison.Ordinal)
               && SymbolEqualityComparer.Default.Equals(asStream.TargetMethod.ContainingType, pipeReader);
    }
}
