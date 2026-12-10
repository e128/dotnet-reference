using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128335: A runtime hash code is used outside an equality hash. Ported from
///     Meridian.Analyzer MER0050.
/// </summary>
/// <remarks>
///     <c lang="csharp">object.GetHashCode</c> is not stable across processes or runs. A
///     value that crosses a durable boundary needs a stable hash. The rule stays silent
///     inside an equality implementation, where the runtime hash is the contract.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RuntimeHashCodeBoundaryAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128335";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Runtime hash code used outside equality",
        "GetHashCode is not stable across runs",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Use a stable hash for a value that is persisted, serialized, logged, or shared across processes.");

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
        context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (invocation.Expression is not MemberAccessExpressionSyntax access
            || !string.Equals(access.Name.Identifier.ValueText, "GetHashCode", StringComparison.Ordinal)
            || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || method.IsStatic
            || method.Parameters.Length is not 0
            || method.ContainingType.SpecialType is SpecialType.System_String
            || IsInsideEqualityImplementation(invocation))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    private static bool IsInsideEqualityImplementation(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is MethodDeclarationSyntax method)
            {
                return string.Equals(method.Identifier.ValueText, "GetHashCode", StringComparison.Ordinal)
                    || string.Equals(method.Identifier.ValueText, "Equals", StringComparison.Ordinal);
            }

            if (ancestor is AccessorDeclarationSyntax or LocalFunctionStatementSyntax)
            {
                return false;
            }
        }

        return false;
    }
}
