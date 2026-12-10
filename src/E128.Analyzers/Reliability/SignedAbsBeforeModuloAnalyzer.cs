using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128344: A signed Math.Abs result is used as the left operand of modulo. Ported
///     from Meridian.Analyzer MER0053.
/// </summary>
/// <remarks>
///     Math.Abs of the minimum integer returns the same negative value. The modulo result
///     then keeps the sign, and a bucket index turns negative. A cast to long or an unsigned
///     type avoids the overflow.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SignedAbsBeforeModuloAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128344";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Signed Math.Abs result used in modulo",
        "Math.Abs can stay negative for the minimum integer",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Cast to long or an unsigned type before the modulo, or guard the minimum value.");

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
        context.RegisterSyntaxNodeAction(AnalyzeModulo, SyntaxKind.ModuloExpression);
    }

    private static void AnalyzeModulo(SyntaxNodeAnalysisContext context)
    {
        var modulo = (BinaryExpressionSyntax)context.Node;
        if (modulo.Left is not InvocationExpressionSyntax invocation
            || invocation.Expression is not MemberAccessExpressionSyntax access
            || !string.Equals(access.Name.Identifier.ValueText, "Abs", StringComparison.Ordinal)
            || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || !string.Equals(
                method.ContainingType.ToDisplayString(),
                "System.Math",
                StringComparison.Ordinal)
            || method.Parameters.Length is not 1
            || !IsSignedInteger(method.Parameters[0].Type))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, modulo.GetLocation()));
    }

    private static bool IsSignedInteger(ITypeSymbol type)
    {
        return type.SpecialType is SpecialType.System_Int16
            or SpecialType.System_Int32
            or SpecialType.System_Int64
            or SpecialType.System_SByte;
    }
}
