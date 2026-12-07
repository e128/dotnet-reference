using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Delegate conversion queries shared by the rules that report a discarded task result.
/// </summary>
internal static class TaskDelegateConversions
{
    internal static bool ConvertsToNonGenericTaskDelegate(
        AnonymousFunctionExpressionSyntax anonymous,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        return semanticModel.GetTypeInfo(anonymous, cancellationToken).ConvertedType
                   is INamedTypeSymbol { TypeKind: TypeKind.Delegate } delegateType
               && delegateType.DelegateInvokeMethod is { } invoke
               && TaskTypes.IsNonGenericTask(invoke.ReturnType);
    }

    internal static bool IsGenericTaskExpression(
        ExpressionSyntax expression,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        return TaskTypes.IsGenericTask(
            semanticModel.GetTypeInfo(expression, cancellationToken).Type);
    }

    internal static IEnumerable<ExpressionSyntax> FindDiscardedTaskResults(
        AnonymousFunctionExpressionSyntax anonymous,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        return AnonymousFunctions.HasAsyncModifier(anonymous)
            ? FindAsyncDiscards(anonymous, semanticModel, cancellationToken)
            : FindGenericReturns(anonymous, semanticModel, cancellationToken);
    }

    private static IEnumerable<ExpressionSyntax> FindGenericReturns(
        AnonymousFunctionExpressionSyntax anonymous,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (anonymous.Block is not { } block)
        {
            if (anonymous.ExpressionBody is { } body
                && IsGenericTaskExpression(body, semanticModel, cancellationToken))
            {
                yield return body;
            }

            yield break;
        }

        foreach (var node in block.DescendantNodes(ShouldDescend))
        {
            if (node is ReturnStatementSyntax { Expression: { } returned }
                && IsGenericTaskExpression(returned, semanticModel, cancellationToken))
            {
                yield return returned;
            }
        }
    }

    private static IEnumerable<ExpressionSyntax> FindAsyncDiscards(
        AnonymousFunctionExpressionSyntax anonymous,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (anonymous.Block is not { } block)
        {
            yield break;
        }

        foreach (var node in block.DescendantNodes(ShouldDescend))
        {
            if (TryGetDiscardedAwait(node, out var awaited)
                && IsGenericTaskExpression(awaited!.Expression, semanticModel, cancellationToken))
            {
                yield return awaited;
            }
        }
    }

    private static bool TryGetDiscardedAwait(SyntaxNode node, out AwaitExpressionSyntax? awaited)
    {
        switch (node)
        {
            case ExpressionStatementSyntax { Expression: AwaitExpressionSyntax bareAwait }:
                awaited = bareAwait;
                return true;

            case AssignmentExpressionSyntax assignment
                when assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
                     && assignment.Left is IdentifierNameSyntax left
                     && string.Equals(left.Identifier.ValueText, "_", StringComparison.Ordinal)
                     && assignment.Right is AwaitExpressionSyntax assignedAwait:
                awaited = assignedAwait;
                return true;

            default:
                awaited = null;
                return false;
        }
    }

    private static bool ShouldDescend(SyntaxNode node)
    {
        return node is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax);
    }
}
