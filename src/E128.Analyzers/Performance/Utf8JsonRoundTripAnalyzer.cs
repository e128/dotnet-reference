using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128462: Reports <c lang="csharp">Encoding.UTF8.GetBytes(JsonSerializer.Serialize(...))</c>.
///     The serializer writes UTF-8, transcodes it to a string, and the encoder transcodes it back.
///     <c lang="csharp">JsonSerializer.SerializeToUtf8Bytes</c> returns the same bytes with no
///     intermediate string.
/// </summary>
/// <remarks>
///     The rule reports only when a <c lang="csharp">SerializeToUtf8Bytes</c> overload takes the
///     same parameters, so the code fix can rename the call. The deserialize direction stays silent:
///     <c lang="csharp">Encoding.UTF8.GetString</c> replaces invalid bytes, and the UTF-8 overload
///     rejects them.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class Utf8JsonRoundTripAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128462";

    internal const string TwinName = "SerializeToUtf8Bytes";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Serialize JSON directly to UTF-8 bytes",
        "Call JsonSerializer.SerializeToUtf8Bytes instead of encoding the Serialize string with Encoding.UTF8",
        "E128-Performance",
        DiagnosticSeverity.Info,
        true,
        "JsonSerializer.Serialize writes UTF-8 and transcodes it to a string. Encoding.UTF8.GetBytes " +
        "then transcodes the string back. SerializeToUtf8Bytes returns the same bytes without the " +
        "intermediate string.");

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
            if (!SyntaxTokenScan.ContainsAny(start.Compilation, ["GetBytes"], start.CancellationToken))
            {
                return;
            }

            var serializerTypes = MetadataTypes.Find(start.Compilation, "System.Text.Json.JsonSerializer");
            var encoding = start.Compilation.GetTypeByMetadataName("System.Text.Encoding");

            if (serializerTypes.IsEmpty || encoding is null)
            {
                return;
            }

            start.RegisterOperationAction(
                operation => Analyze(operation, serializerTypes, encoding),
                OperationKind.Invocation);
        });
    }

    private static void Analyze(
        OperationAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> serializerTypes,
        INamedTypeSymbol encoding)
    {
        var getBytes = (IInvocationOperation)context.Operation;

        if (!string.Equals(getBytes.TargetMethod.Name, "GetBytes", StringComparison.Ordinal)
            || getBytes.Arguments.Length is not 1
            || getBytes.TargetMethod.Parameters[0].Type.SpecialType is not SpecialType.System_String
            || !IsUtf8Property(getBytes.Instance, encoding)
            || getBytes.Arguments[0].Value is not IInvocationOperation serialize
            || !IsRenameableSerialize(serialize, serializerTypes))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, getBytes.Syntax.GetLocation()));
    }

    private static bool IsUtf8Property(IOperation? instance, INamedTypeSymbol encoding)
    {
        return instance is IPropertyReferenceOperation { Property: { IsStatic: true } property }
               && string.Equals(property.Name, "UTF8", StringComparison.Ordinal)
               && SymbolEqualityComparer.Default.Equals(property.ContainingType, encoding);
    }

    private static bool IsRenameableSerialize(
        IInvocationOperation serialize,
        ImmutableArray<INamedTypeSymbol> serializerTypes)
    {
        var method = serialize.TargetMethod;

        return string.Equals(method.Name, "Serialize", StringComparison.Ordinal)
               && method.ReturnType.SpecialType is SpecialType.System_String
               && MetadataTypes.Contains(serializerTypes, method.ContainingType)
               && serialize.Syntax is InvocationExpressionSyntax
               {
                   Expression: MemberAccessExpressionSyntax or SimpleNameSyntax
               }
               && OverloadTwin.Exists(method, TwinName, null);
    }
}
