using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

internal static class UnlinkedTimeoutTokenAnalysis
{
    internal const string CancellationTokenSourceName = "CancellationTokenSource";

    private const string CreateLinkedName = "CreateLinkedTokenSource";

    private const string TokenName = "Token";

    internal static bool NeedsReport(
        BlockSyntax body,
        UnlinkedTimeoutSource source,
        ImmutableArray<IParameterSymbol> callerTokens,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (IsLinkedWithCaller(body, source, callerTokens, model, cancellationToken))
        {
            return false;
        }

        var linkedLocals = CollectLinkedLocals(body, source, model, cancellationToken);
        var tokenAliases = CollectTokenAliases(body, source, linkedLocals, model, cancellationToken);
        return AwaitedCallsUseSource(body, source, linkedLocals, tokenAliases, model, cancellationToken);
    }

    private static bool IsLinkedWithCaller(
        SyntaxNode body,
        UnlinkedTimeoutSource source,
        ImmutableArray<IParameterSymbol> callerTokens,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var invocation in TopLevelNodes(body).OfType<InvocationExpressionSyntax>())
        {
            if (IsCreateLinkedTokenSource(invocation, model, cancellationToken)
                && ArgumentsContainSourceToken(invocation.ArgumentList, source.Local, model, cancellationToken)
                && ArgumentsContainCallerToken(invocation.ArgumentList, callerTokens, model, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCreateLinkedTokenSource(
        InvocationExpressionSyntax invocation,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return string.Equals(InvocationNames.GetName(invocation), CreateLinkedName, StringComparison.Ordinal)
               && model.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol method
               && method.IsStatic
               && TypeSymbols.IsNamed(method.ContainingType, CancellationTokenSourceName, "System.Threading");
    }

    private static bool ArgumentsContainSourceToken(
        ArgumentListSyntax arguments,
        ILocalSymbol source,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var argument in arguments.Arguments)
        {
            if (IsTokenOf(argument.Expression, source, model, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ArgumentsContainCallerToken(
        ArgumentListSyntax arguments,
        ImmutableArray<IParameterSymbol> callerTokens,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var argument in arguments.Arguments)
        {
            if (IsCallerToken(argument.Expression, callerTokens, model, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCallerToken(
        ExpressionSyntax expression,
        ImmutableArray<IParameterSymbol> callerTokens,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (model.GetSymbolInfo(expression, cancellationToken).Symbol is not IParameterSymbol parameter)
        {
            return false;
        }

        foreach (var caller in callerTokens)
        {
            if (SymbolEqualityComparer.Default.Equals(caller, parameter))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsTokenOf(
        ExpressionSyntax expression,
        ILocalSymbol local,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return ExpressionUnwrapper.Parentheses(expression) is MemberAccessExpressionSyntax access
               && string.Equals(access.Name.Identifier.ValueText, TokenName, StringComparison.Ordinal)
               && model.GetSymbolInfo(access.Expression, cancellationToken).Symbol is ILocalSymbol receiver
               && SymbolEqualityComparer.Default.Equals(receiver, local);
    }

    private static ImmutableArray<ILocalSymbol> CollectLinkedLocals(
        BlockSyntax body,
        UnlinkedTimeoutSource source,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var builder = ImmutableArray.CreateBuilder<ILocalSymbol>();
        foreach (var variable in TopLevelNodes(body).OfType<VariableDeclaratorSyntax>())
        {
            if (variable.Initializer?.Value is InvocationExpressionSyntax invocation
                && IsCreateLinkedTokenSource(invocation, model, cancellationToken)
                && ArgumentsContainSourceToken(invocation.ArgumentList, source.Local, model, cancellationToken)
                && model.GetDeclaredSymbol(variable, cancellationToken) is ILocalSymbol local)
            {
                builder.Add(local);
            }
        }

        return builder.ToImmutable();
    }

    private static ImmutableArray<ILocalSymbol> CollectTokenAliases(
        BlockSyntax body,
        UnlinkedTimeoutSource source,
        ImmutableArray<ILocalSymbol> linkedLocals,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var builder = ImmutableArray.CreateBuilder<ILocalSymbol>();
        foreach (var variable in TopLevelNodes(body).OfType<VariableDeclaratorSyntax>())
        {
            if (variable.Initializer?.Value is not ExpressionSyntax value
                || model.GetDeclaredSymbol(variable, cancellationToken) is not ILocalSymbol local)
            {
                continue;
            }

            if (IsTokenOf(value, source.Local, model, cancellationToken)
                || IsTokenOfLinked(value, linkedLocals, model, cancellationToken))
            {
                builder.Add(local);
            }
        }

        return builder.ToImmutable();
    }

    private static bool IsTokenOfLinked(
        ExpressionSyntax expression,
        ImmutableArray<ILocalSymbol> linkedLocals,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var linked in linkedLocals)
        {
            if (IsTokenOf(expression, linked, model, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool AwaitedCallsUseSource(
        BlockSyntax body,
        UnlinkedTimeoutSource source,
        ImmutableArray<ILocalSymbol> linkedLocals,
        ImmutableArray<ILocalSymbol> tokenAliases,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var awaitExpression in TopLevelNodes(body).OfType<AwaitExpressionSyntax>())
        {
            var expression = awaitExpression.Expression;
            if (HasInvocation(expression)
                && ContainsTokenReference(expression, source, linkedLocals, tokenAliases, model, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasInvocation(ExpressionSyntax expression)
    {
        foreach (var node in expression.DescendantNodesAndSelf())
        {
            if (node is InvocationExpressionSyntax)
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsTokenReference(
        ExpressionSyntax expression,
        UnlinkedTimeoutSource source,
        ImmutableArray<ILocalSymbol> linkedLocals,
        ImmutableArray<ILocalSymbol> tokenAliases,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var node in expression.DescendantNodesAndSelf())
        {
            if (node is MemberAccessExpressionSyntax access
                && string.Equals(access.Name.Identifier.ValueText, TokenName, StringComparison.Ordinal)
                && model.GetSymbolInfo(access.Expression, cancellationToken).Symbol is ILocalSymbol carrier
                && IsCarrier(carrier, source, linkedLocals))
            {
                return true;
            }

            if (node is IdentifierNameSyntax identifier
                && model.GetSymbolInfo(identifier, cancellationToken).Symbol is ILocalSymbol alias
                && ContainsLocal(tokenAliases, alias))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCarrier(
        ILocalSymbol candidate,
        UnlinkedTimeoutSource source,
        ImmutableArray<ILocalSymbol> linkedLocals)
    {
        return SymbolEqualityComparer.Default.Equals(candidate, source.Local)
               || ContainsLocal(linkedLocals, candidate);
    }

    private static bool ContainsLocal(ImmutableArray<ILocalSymbol> locals, ILocalSymbol candidate)
    {
        foreach (var local in locals)
        {
            if (SymbolEqualityComparer.Default.Equals(local, candidate))
            {
                return true;
            }
        }

        return false;
    }

    internal static IEnumerable<SyntaxNode> TopLevelNodes(SyntaxNode node)
    {
        return node.DescendantNodes(
            static candidate => candidate is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax));
    }
}
