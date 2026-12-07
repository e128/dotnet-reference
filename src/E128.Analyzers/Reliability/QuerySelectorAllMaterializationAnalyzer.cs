using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class QuerySelectorAllMaterializationAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128076";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Materialize a live DOM collection before iterating",
        "This DOM collection is live — add .ToList() before iterating to prevent mutation errors",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "AngleSharp's document.All and GetElementsByTagName collections reflect DOM mutations. " +
        "Iterating a live collection inside a loop that modifies the DOM causes skipped or duplicate elements. " +
        "QuerySelectorAll returns a static snapshot, so it stays silent.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeNode, SyntaxKind.ForEachStatement);
    }

    private static void AnalyzeNode(SyntaxNodeAnalysisContext context)
    {
        var forEach = (ForEachStatementSyntax)context.Node;
        var expression = forEach.Expression;

        if (TryReportLiveCollection(context, expression, expression))
        {
            return;
        }

        if (expression is not IdentifierNameSyntax identifier)
        {
            return;
        }

        AnalyzeVariableAssignment(context, identifier);
    }

    private static bool TryReportLiveCollection(
        SyntaxNodeAnalysisContext context,
        SyntaxNode node,
        SyntaxNode root)
    {
        foreach (var candidate in node.DescendantNodesAndSelf())
        {
            if (!IsLiveCollection(context, candidate) || HasMaterializingParent(candidate, root))
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(Rule, candidate.GetLocation()));
            return true;
        }

        return false;
    }

    private static bool IsLiveCollection(SyntaxNodeAnalysisContext context, SyntaxNode node)
    {
        switch (node)
        {
            case InvocationExpressionSyntax invocation:
                return context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
                           is IMethodSymbol method
                       && AngleSharpCollections.Classify(method) is AngleSharpCollectionKind.Live;

            case MemberAccessExpressionSyntax memberAccess:
                return context.SemanticModel.GetSymbolInfo(memberAccess, context.CancellationToken).Symbol
                           is IPropertySymbol property
                       && AngleSharpCollections.IsLiveAllProperty(property);

            default:
                return false;
        }
    }

    private static void AnalyzeVariableAssignment(
        SyntaxNodeAnalysisContext context,
        IdentifierNameSyntax identifier)
    {
        var symbolInfo = context.SemanticModel.GetSymbolInfo(identifier, context.CancellationToken);
        if (symbolInfo.Symbol is not ILocalSymbol local)
        {
            return;
        }

        foreach (var syntaxRef in local.DeclaringSyntaxReferences)
        {
            var declaratorNode = syntaxRef.GetSyntax(context.CancellationToken);
            if (declaratorNode is not VariableDeclaratorSyntax declarator || declarator.Initializer is null)
            {
                continue;
            }

            if (TryReportInitializer(context, declarator.Initializer.Value))
            {
                return;
            }
        }
    }

    private static bool TryReportInitializer(SyntaxNodeAnalysisContext context, ExpressionSyntax initExpression)
    {
        foreach (var node in initExpression.DescendantNodesAndSelf())
        {
            if (!IsLiveCollection(context, node)
                || IsInsideLambda(node, initExpression)
                || HasMaterializingParent(node, initExpression))
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(Rule, node.GetLocation()));
            return true;
        }

        return false;
    }

    private static bool IsInsideLambda(SyntaxNode node, SyntaxNode boundary)
    {
        var current = node.Parent;
        while (current is not null && current != boundary)
        {
            if (current is LambdaExpressionSyntax)
            {
                return true;
            }

            current = current.Parent;
        }

        return false;
    }

    private static bool HasMaterializingParent(SyntaxNode collectionNode, SyntaxNode root)
    {
        var current = collectionNode;

        while (current != root)
        {
            var parent = current.Parent;
            if (parent is null)
            {
                break;
            }

            if (parent is MemberAccessExpressionSyntax memberAccess
                && memberAccess.Expression == current
                && memberAccess.Parent is InvocationExpressionSyntax parentInvocation)
            {
                var methodName = memberAccess.Name.Identifier.ValueText;
                if (string.Equals(methodName, "ToList", StringComparison.Ordinal)
                    || string.Equals(methodName, "ToArray", StringComparison.Ordinal))
                {
                    return true;
                }

                current = parentInvocation;
                continue;
            }

            break;
        }

        return false;
    }
}
