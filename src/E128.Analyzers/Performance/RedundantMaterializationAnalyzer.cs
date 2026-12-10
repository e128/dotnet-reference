using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128342: A ToList or ToArray call copies a value that is already materialized.
///     Ported from ZeroAlloc.Analyzers ZA0108.
/// </summary>
/// <remarks>
///     ToList on a List and ToArray on an array allocate a shallow copy. The copy adds no
///     value, and the caller can use the original reference.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RedundantMaterializationAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128342";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Redundant ToList or ToArray call",
        "The value is already materialized, so the copy is redundant",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "Use the original value instead of a shallow copy.");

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
        if (invocation.ArgumentList.Arguments.Count is not 0
            || invocation.Expression is not MemberAccessExpressionSyntax access
            || !CopiesMaterializedValue(access, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    private static bool CopiesMaterializedValue(
        MemberAccessExpressionSyntax access,
        SyntaxNodeAnalysisContext context)
    {
        var name = access.Name.Identifier.ValueText;
        var receiverType = context.SemanticModel.GetTypeInfo(access.Expression, context.CancellationToken).Type;
        if (receiverType is null)
        {
            return false;
        }

        if (string.Equals(name, "ToArray", StringComparison.Ordinal))
        {
            return receiverType is IArrayTypeSymbol;
        }

        return string.Equals(name, "ToList", StringComparison.Ordinal)
            && receiverType is INamedTypeSymbol named
            && named.IsGenericType
            && string.Equals(named.Name, "List", StringComparison.Ordinal)
            && string.Equals(
                named.ContainingNamespace.ToDisplayString(),
                "System.Collections.Generic",
                StringComparison.Ordinal);
    }
}
