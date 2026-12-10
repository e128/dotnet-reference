using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128334: A multi-byte BitConverter conversion has no explicit byte order. Ported from
///     Meridian.Analyzer MER0055.
/// </summary>
/// <remarks>
///     BitConverter uses the host byte order. Data that crosses a machine boundary needs an
///     order that both sides agree on. A BinaryPrimitives method names the order.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BitConverterByteOrderAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128334";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Multi-byte BitConverter call has no explicit byte order",
        "Use a BinaryPrimitives method that names the byte order",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "BitConverter uses the host byte order. A cross-machine value needs an explicit order.");

    private static readonly ImmutableHashSet<string> MultiByteMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "ToInt16",
        "ToInt32",
        "ToInt64",
        "ToUInt16",
        "ToUInt32",
        "ToUInt64",
        "ToSingle",
        "ToDouble",
        "GetBytes");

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
            var bitConverterType = start.Compilation.GetTypeByMetadataName("System.BitConverter");
            if (bitConverterType is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, bitConverterType),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, INamedTypeSymbol bitConverterType)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (invocation.Expression is not MemberAccessExpressionSyntax access
            || !MultiByteMethods.Contains(access.Name.Identifier.ValueText)
            || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || !SymbolEqualityComparer.Default.Equals(method.ContainingType, bitConverterType)
            || !IsMultiByteCall(method)
            || HasByteOrderBranch(invocation))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    private static bool IsMultiByteCall(IMethodSymbol method)
    {
        return !string.Equals(method.Name, "GetBytes", StringComparison.Ordinal)
            || (method.Parameters.Length is 1
                && method.Parameters[0].Type.SpecialType is not (
                    SpecialType.System_Byte
                    or SpecialType.System_SByte
                    or SpecialType.System_Boolean
                    or SpecialType.System_Char));
    }

    private static bool HasByteOrderBranch(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            var condition = ancestor switch
            {
                IfStatementSyntax statement => statement.Condition,
                ConditionalExpressionSyntax expression => expression.Condition,
                WhileStatementSyntax statement => statement.Condition,
                _ => null
            };

            if (condition is not null && ReferencesLittleEndian(condition))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ReferencesLittleEndian(ExpressionSyntax condition)
    {
        foreach (var memberAccess in condition.DescendantNodesAndSelf().OfType<MemberAccessExpressionSyntax>())
        {
            if (string.Equals(memberAccess.Name.Identifier.ValueText, "IsLittleEndian", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
