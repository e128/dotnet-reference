using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128271: Creating a MemoryStream over a byte array only to call ToArray copies the array.
///     The stream wraps the array without a copy, and ToArray allocates a second array with the same
///     bytes.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MemoryStreamRoundTripCopyAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128271";

    private const string MemoryStreamMetadataName = "System.IO.MemoryStream";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "MemoryStream round trip copies a byte array",
        "'new MemoryStream({0}).ToArray()' copies the array; use the array directly, or Clone it when an independent copy is required",
        "E128-Performance",
        DiagnosticSeverity.Info,
        true,
        "MemoryStream wraps a byte array without copying it. ToArray then allocates a second array. " +
        "Use the original array when a read-only view is enough, or Clone it when the caller needs an " +
        "independent copy.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(static startContext =>
        {
            var memoryStreamType = startContext.Compilation.GetTypeByMetadataName(MemoryStreamMetadataName);
            if (memoryStreamType is null)
            {
                return;
            }

            startContext.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, memoryStreamType),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, INamedTypeSymbol memoryStreamType)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        if (invocation.Expression is not MemberAccessExpressionSyntax access
            || !string.Equals(access.Name.Identifier.ValueText, "ToArray", StringComparison.Ordinal)
            || invocation.ArgumentList.Arguments.Count is not 0)
        {
            return;
        }

        var receiver = Unwrap(access.Expression);
        if (receiver is not BaseObjectCreationExpressionSyntax creation
            || creation.ArgumentList is not { Arguments.Count: 1 } argumentList
            || !IsByteArray(argumentList.Arguments[0].Expression, context))
        {
            return;
        }

        if (context.SemanticModel.GetTypeInfo(creation, context.CancellationToken).Type is not { } createdType
            || !SymbolEqualityComparer.Default.Equals(createdType, memoryStreamType))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            invocation.GetLocation(),
            argumentList.Arguments[0].Expression.ToString()));
    }

    private static ExpressionSyntax Unwrap(ExpressionSyntax expression)
    {
        var current = expression;
        while (current is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized.Expression;
        }

        return current;
    }

    private static bool IsByteArray(ExpressionSyntax expression, SyntaxNodeAnalysisContext context)
    {
        return context.SemanticModel.GetTypeInfo(expression, context.CancellationToken).Type
               is IArrayTypeSymbol { ElementType.SpecialType: SpecialType.System_Byte };
    }
}
