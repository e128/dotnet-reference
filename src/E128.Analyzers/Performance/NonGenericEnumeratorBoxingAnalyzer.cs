using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NonGenericEnumeratorBoxingAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128409";

    private const string EnumerableMetadataName = "System.Collections.IEnumerable";
    private const string EnumeratorMetadataName = "System.Collections.IEnumerator";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Non-generic enumerator boxes value-type elements",
        "The non-generic '{0}' enumerator returns object and boxes value-type elements — use IEnumerable<T> or IEnumerator<T>",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "IEnumerator.Current returns object, so a value-type element is boxed on every iteration. " +
        "The generic IEnumerable<T> and IEnumerator<T> keep the element type.");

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
            var enumerableType = start.Compilation.GetTypeByMetadataName(EnumerableMetadataName);
            var enumeratorType = start.Compilation.GetTypeByMetadataName(EnumeratorMetadataName);
            if (enumerableType is null || enumeratorType is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeForEach(nodeContext, enumerableType),
                SyntaxKind.ForEachStatement);
            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, enumeratorType),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeForEach(SyntaxNodeAnalysisContext context, INamedTypeSymbol enumerableType)
    {
        var loop = (ForEachStatementSyntax)context.Node;
        if (!MatchesType(
                context.SemanticModel.GetTypeInfo(loop.Expression, context.CancellationToken).Type,
                enumerableType))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, loop.Expression.GetLocation(), "IEnumerable"));
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, INamedTypeSymbol enumeratorType)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (invocation.Expression is not MemberAccessExpressionSyntax access
            || !string.Equals(access.Name.Identifier.ValueText, "MoveNext", StringComparison.Ordinal)
            || invocation.ArgumentList.Arguments.Count is not 0
            || !MatchesType(
                context.SemanticModel.GetTypeInfo(access.Expression, context.CancellationToken).Type,
                enumeratorType)
            || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || !SymbolEqualityComparer.Default.Equals(method.ContainingType, enumeratorType))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation(), "IEnumerator"));
    }

    private static bool MatchesType(ITypeSymbol? type, INamedTypeSymbol target)
    {
        return type is not null && SymbolEqualityComparer.Default.Equals(type, target);
    }
}
