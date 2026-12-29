using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128372: Reading <c lang="csharp">X509Certificate2.RawData</c> allocates a copy of the certificate bytes.
/// </summary>
/// <remarks>
///     The rule runs only when the compilation's <c lang="csharp">X509Certificate2</c> has a
///     <c lang="csharp">RawDataMemory</c> member. <c lang="csharp">RawDataMemory.Span</c> reads the same bytes
///     without the copy.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CertificateRawDataCopyAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128372";

    internal const string RawDataName = "RawData";

    internal const string RawDataMemoryName = "RawDataMemory";

    private const string CertificateMetadataName = "System.Security.Cryptography.X509Certificates.X509Certificate2";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Certificate RawData allocates a copy",
        "RawData copies the certificate; RawDataMemory.Span avoids the allocation",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "Read RawDataMemory.Span instead of RawData when the caller does not need an array.");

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
            if (start.Compilation.GetTypeByMetadataName(CertificateMetadataName) is not { } certificate
                || !HasRawDataMemory(certificate))
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeAccess(nodeContext, certificate),
                SyntaxKind.SimpleMemberAccessExpression);
        });
    }

    /// <summary>
    ///     Returns true when <paramref name="certificate" /> has a <c lang="csharp">RawDataMemory</c> property.
    ///     The analyzer and the fix provider call this one helper.
    /// </summary>
    internal static bool HasRawDataMemory(INamedTypeSymbol certificate)
    {
        return certificate.GetMembers(RawDataMemoryName).OfType<IPropertySymbol>().Any();
    }

    private static void AnalyzeAccess(SyntaxNodeAnalysisContext context, INamedTypeSymbol certificate)
    {
        var access = (MemberAccessExpressionSyntax)context.Node;
        if (!string.Equals(access.Name.Identifier.ValueText, RawDataName, StringComparison.Ordinal)
            || IsInsideNameof(access)
            || context.SemanticModel.GetSymbolInfo(access, context.CancellationToken).Symbol is not IPropertySymbol property
            || !TypeSymbols.Matches(property.ContainingType, certificate))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, access.GetLocation()));
    }

    private static bool IsInsideNameof(MemberAccessExpressionSyntax access)
    {
        return access.Parent is ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax call }
               && InvocationNames.GetName(call) is { } name
               && string.Equals(name, "nameof", StringComparison.Ordinal);
    }
}
