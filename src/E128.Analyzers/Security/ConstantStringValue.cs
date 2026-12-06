using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Security;

/// <summary>
///     Resolves an expression to a string value written in source. A literal and a
///     <c lang="csharp">const</c> resolve directly. A local or a <c lang="csharp">readonly</c> field resolves
///     through its initializer when no later assignment targets it. A parameter, a mutable
///     field, and a value from a method call do not resolve.
/// </summary>
internal static class ConstantStringValue
{
    /// <summary>
    ///     Returns true when the expression resolves to a string written in source.
    /// </summary>
    internal static bool IsHardcodedString(
        ExpressionSyntax expression,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return TryResolve(
                   expression,
                   model,
                   new HashSet<ISymbol>(SymbolEqualityComparer.Default),
                   cancellationToken)
               is not null;
    }

    /// <summary>
    ///     Returns the string value written in source, or null when the expression does not resolve.
    /// </summary>
    internal static string? TryResolve(
        ExpressionSyntax expression,
        SemanticModel model,
        HashSet<ISymbol> visited,
        CancellationToken cancellationToken)
    {
        var current = Unwrap(expression);

        if (model.GetConstantValue(current, cancellationToken) is { HasValue: true, Value: string text })
        {
            return text;
        }

        return TryResolveSymbol(current, model, visited, cancellationToken);
    }

    private static string? TryResolveSymbol(
        ExpressionSyntax current,
        SemanticModel model,
        HashSet<ISymbol> visited,
        CancellationToken cancellationToken)
    {
        if (current is not IdentifierNameSyntax and not MemberAccessExpressionSyntax
            || model.GetSymbolInfo(current, cancellationToken).Symbol is not { } symbol
            || symbol is not (ILocalSymbol or IFieldSymbol))
        {
            return null;
        }

        return ResolveSymbol(symbol, current.SyntaxTree, model, visited, cancellationToken);
    }

    private static string? ResolveSymbol(
        ISymbol symbol,
        SyntaxTree syntaxTree,
        SemanticModel model,
        HashSet<ISymbol> visited,
        CancellationToken cancellationToken)
    {
        if (!visited.Add(symbol)
            || !CanFollow(symbol, syntaxTree)
            || HasReassignment(symbol, model, cancellationToken)
            || Initializer(symbol, cancellationToken) is not { } initializer)
        {
            return null;
        }

        return TryResolve(initializer, model, visited, cancellationToken);
    }

    private static bool CanFollow(ISymbol symbol, SyntaxTree syntaxTree)
    {
        if (symbol is not IFieldSymbol field)
        {
            return true;
        }

        return (field.IsConst || field.IsReadOnly)
               && field.DeclaringSyntaxReferences.Any(reference => reference.SyntaxTree == syntaxTree);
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

    internal static ExpressionSyntax? Initializer(ISymbol symbol, CancellationToken cancellationToken)
    {
        foreach (var reference in symbol.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(cancellationToken) is VariableDeclaratorSyntax { Initializer.Value: { } value })
            {
                return value;
            }
        }

        return null;
    }

    internal static bool HasReassignment(
        ISymbol symbol,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var declaration = symbol.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellationToken);
        if (declaration is null)
        {
            return true;
        }

        foreach (var node in Scope(symbol, declaration, cancellationToken).DescendantNodes())
        {
            if (IsAssignmentTo(node, symbol, model, cancellationToken)
                || IsIncrementOf(node, symbol, model, cancellationToken)
                || IsRefOrOutArgument(node, symbol, model, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static SyntaxNode Scope(ISymbol symbol, SyntaxNode declaration, CancellationToken cancellationToken)
    {
        if (symbol is IFieldSymbol)
        {
            return declaration.SyntaxTree.GetRoot(cancellationToken);
        }

        return declaration.Ancestors().FirstOrDefault(static ancestor =>
                   ancestor is BaseMethodDeclarationSyntax
                       or LocalFunctionStatementSyntax
                       or AnonymousFunctionExpressionSyntax)
               ?? declaration.SyntaxTree.GetRoot(cancellationToken);
    }

    private static bool IsAssignmentTo(
        SyntaxNode node,
        ISymbol symbol,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return node is AssignmentExpressionSyntax assignment
               && model.GetSymbolInfo(assignment.Left, cancellationToken).Symbol is { } target
               && SymbolEqualityComparer.Default.Equals(target, symbol);
    }

    private static bool IsIncrementOf(
        SyntaxNode node,
        ISymbol symbol,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var operand = node switch
        {
            PostfixUnaryExpressionSyntax postfix
                when postfix.IsKind(SyntaxKind.PostIncrementExpression)
                     || postfix.IsKind(SyntaxKind.PostDecrementExpression) => postfix.Operand,
            PrefixUnaryExpressionSyntax prefix
                when prefix.IsKind(SyntaxKind.PreIncrementExpression)
                     || prefix.IsKind(SyntaxKind.PreDecrementExpression) => prefix.Operand,
            _ => null
        };

        return operand is not null
               && model.GetSymbolInfo(operand, cancellationToken).Symbol is { } target
               && SymbolEqualityComparer.Default.Equals(target, symbol);
    }

    private static bool IsRefOrOutArgument(
        SyntaxNode node,
        ISymbol symbol,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        return node is ArgumentSyntax argument
               && (argument.RefKindKeyword.IsKind(SyntaxKind.OutKeyword)
                   || argument.RefKindKeyword.IsKind(SyntaxKind.RefKeyword))
               && model.GetSymbolInfo(argument.Expression, cancellationToken).Symbol is { } target
               && SymbolEqualityComparer.Default.Equals(target, symbol);
    }
}
