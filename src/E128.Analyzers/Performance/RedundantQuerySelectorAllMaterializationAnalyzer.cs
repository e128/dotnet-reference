using System;
using System.Collections.Immutable;
using E128.Analyzers.Reliability;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128298: Flags a ToList snapshot of a static QuerySelectorAll result that only feeds an
///     enumerate-and-remove loop.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RedundantQuerySelectorAllMaterializationAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128298";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "QuerySelectorAll materialization is redundant",
        "QuerySelectorAll already returns a static collection, so the ToList snapshot is unnecessary",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "The loop mutates the DOM while it enumerates a QuerySelectorAll result. The result is a " +
        "static NodeList, so the ToList allocation buys nothing.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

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
        var toList = (InvocationExpressionSyntax)context.Node;
        if (toList.Parent is not ForEachStatementSyntax forEach
            || !IsToList(toList, context.SemanticModel, context.CancellationToken, out var receiver)
            || receiver is not InvocationExpressionSyntax query
            || !IsStaticQuery(query, context.SemanticModel, context.CancellationToken)
            || !MutatesTheDom(forEach))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, toList.GetLocation()));
    }

    private static bool IsToList(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        System.Threading.CancellationToken cancellationToken,
        out ExpressionSyntax? receiver)
    {
        receiver = null;

        if (invocation.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ToList" } access
            || semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method
            || !string.Equals(method.Name, "ToList", StringComparison.Ordinal)
            || !TypeSymbols.IsNamed(method.ContainingType, "Enumerable", "System.Linq"))
        {
            return false;
        }

        receiver = access.Expression;
        return true;
    }

    private static bool IsStaticQuery(
        InvocationExpressionSyntax query,
        SemanticModel semanticModel,
        System.Threading.CancellationToken cancellationToken)
    {
        return semanticModel.GetSymbolInfo(query, cancellationToken).Symbol is IMethodSymbol method
               && AngleSharpCollections.Classify(method) is AngleSharpCollectionKind.Static;
    }

    private static bool MutatesTheDom(ForEachStatementSyntax forEach)
    {
        if (forEach.Statement is not { } body)
        {
            return false;
        }

        foreach (var node in body.DescendantNodes())
        {
            if (node is InvocationExpressionSyntax invocation
                && InvocationNames.GetName(invocation) is { } name
                && (string.Equals(name, "Remove", StringComparison.Ordinal)
                    || string.Equals(name, "RemoveChild", StringComparison.Ordinal)
                    || string.Equals(name, "RemoveAll", StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }
}
