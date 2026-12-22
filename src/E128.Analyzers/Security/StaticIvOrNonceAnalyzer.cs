using System;
using System.Collections.Immutable;
using E128.Analyzers.Testing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     E128296: Flags a cipher that uses a literal or reused initialization vector or nonce.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class StaticIvOrNonceAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128296";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Cipher uses a literal or reused IV or nonce",
        "The cipher uses a literal or static value for '{0}', so repeated encryptions reuse the same input",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "An IV or nonce must be unpredictable and unique for each encryption. A literal value " +
        "or a static field reuses it across calls and weakens confidentiality.");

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
            if (XunitTestHelper.IsTestCompilation(start.Compilation, start.CancellationToken))
            {
                return;
            }

            if (!SyntaxTokenScan.ContainsAny(start.Compilation, ["IV", "Encrypt", "Decrypt"], start.CancellationToken))
            {
                return;
            }

            var symmetricAlgorithm = start.Compilation.GetTypeByMetadataName(
                "System.Security.Cryptography.SymmetricAlgorithm");
            var aesGcm = start.Compilation.GetTypeByMetadataName(
                "System.Security.Cryptography.AesGcm");
            var aesCcm = start.Compilation.GetTypeByMetadataName(
                "System.Security.Cryptography.AesCcm");

            if (symmetricAlgorithm is not null)
            {
                start.RegisterSyntaxNodeAction(
                    nodeContext => AnalyzeIvAssignment(nodeContext, symmetricAlgorithm),
                    SyntaxKind.SimpleAssignmentExpression);
            }

            if (aesGcm is not null || aesCcm is not null)
            {
                start.RegisterSyntaxNodeAction(
                    nodeContext => AnalyzeNonceArgument(nodeContext, aesGcm, aesCcm),
                    SyntaxKind.InvocationExpression);
            }
        });
    }

    private static void AnalyzeIvAssignment(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol symmetricAlgorithm)
    {
        var assignment = (AssignmentExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(assignment.Left, context.CancellationToken).Symbol
                is not IPropertySymbol { Name: "IV" } property
            || !TypeSymbols.DerivesFrom(property.ContainingType, symmetricAlgorithm)
            || ConstantSources.Classify(
                assignment.Right,
                context.SemanticModel,
                context.CancellationToken) is ConstantSourceKind.None)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, assignment.Right.GetLocation(), "IV"));
    }

    private static void AnalyzeNonceArgument(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol? aesGcm,
        INamedTypeSymbol? aesCcm)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
                is not IMethodSymbol method
            || !IsAeadCipher(method.ContainingType, aesGcm, aesCcm)
            || !string.Equals(method.Name, "Encrypt", StringComparison.Ordinal)
               && !string.Equals(method.Name, "Decrypt", StringComparison.Ordinal)
            || invocation.ArgumentList.Arguments.Count is 0
            || ConstantSources.Classify(
                invocation.ArgumentList.Arguments[0].Expression,
                context.SemanticModel,
                context.CancellationToken) is ConstantSourceKind.None)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            invocation.ArgumentList.Arguments[0].GetLocation(),
            "nonce"));
    }

    private static bool IsAeadCipher(
        INamedTypeSymbol? type,
        INamedTypeSymbol? aesGcm,
        INamedTypeSymbol? aesCcm)
    {
        return TypeSymbols.Matches(type, aesGcm) || TypeSymbols.Matches(type, aesCcm);
    }
}
