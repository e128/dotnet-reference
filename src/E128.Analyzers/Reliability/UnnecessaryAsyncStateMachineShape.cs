using System;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Reliability;

/// <summary>
///     Matches an <c lang="csharp">async</c> method or local function whose only await ends the body
///     and returns a task of the declared return type. E128325 and its code fix share the match.
/// </summary>
internal static class UnnecessaryAsyncStateMachineShape
{
    internal sealed class Match
    {
        internal Match(
            SyntaxNode function,
            SyntaxToken asyncToken,
            AwaitExpressionSyntax awaitExpression,
            ExpressionSyntax inner,
            StatementSyntax? terminalStatement,
            bool isSoleStatement)
        {
            Function = function;
            AsyncToken = asyncToken;
            AwaitExpression = awaitExpression;
            Inner = inner;
            TerminalStatement = terminalStatement;
            IsSoleStatement = isSoleStatement;
        }

        internal SyntaxNode Function { get; }

        internal SyntaxToken AsyncToken { get; }

        internal AwaitExpressionSyntax AwaitExpression { get; }

        internal ExpressionSyntax Inner { get; }

        internal StatementSyntax? TerminalStatement { get; }

        internal bool IsSoleStatement { get; }
    }

    private sealed class Terminal
    {
        internal Terminal(AwaitExpressionSyntax awaitExpression, StatementSyntax? statement, SyntaxNode scope, bool isSole)
        {
            Await = awaitExpression;
            Statement = statement;
            Scope = scope;
            IsSole = isSole;
        }

        internal AwaitExpressionSyntax Await { get; }

        internal StatementSyntax? Statement { get; }

        internal SyntaxNode Scope { get; }

        internal bool IsSole { get; }
    }

    internal static Match? TryMatch(SemanticModel semanticModel, SyntaxNode function, CancellationToken cancellationToken)
    {
        SyntaxTokenList modifiers;
        BlockSyntax? body;
        ArrowExpressionClauseSyntax? arrow;
        IMethodSymbol? symbol;
        switch (function)
        {
            case MethodDeclarationSyntax method:
                modifiers = method.Modifiers;
                body = method.Body;
                arrow = method.ExpressionBody;
                symbol = semanticModel.GetDeclaredSymbol(method, cancellationToken);
                break;
            case LocalFunctionStatementSyntax local:
                modifiers = local.Modifiers;
                body = local.Body;
                arrow = local.ExpressionBody;
                symbol = semanticModel.GetDeclaredSymbol(local, cancellationToken);
                break;
            default:
                return null;
        }

        var asyncToken = modifiers.FirstOrDefault(static modifier => modifier.IsKind(SyntaxKind.AsyncKeyword));
        if (asyncToken.IsKind(SyntaxKind.None)
            || symbol is not { ReturnsByRef: false, ReturnType: INamedTypeSymbol returnType }
            || !(TaskTypes.IsNonGenericTask(returnType) || TaskTypes.IsGenericTask(returnType)))
        {
            return null;
        }

        var returnsNonGeneric = TaskTypes.IsNonGenericTask(returnType);
        if (FindTerminal(arrow, body, returnsNonGeneric) is not { } terminal
            || !HasOnlyTheTerminalAwait(terminal.Scope, terminal.Statement is ReturnStatementSyntax))
        {
            return null;
        }

        var inner = UnwrapOperand(semanticModel, terminal.Await.Expression, cancellationToken);
        return SymbolEqualityComparer.Default.Equals(semanticModel.GetTypeInfo(inner, cancellationToken).Type, returnType)
            ? new Match(function, asyncToken, terminal.Await, inner, terminal.Statement, terminal.IsSole)
            : null;
    }

    private static Terminal? FindTerminal(ArrowExpressionClauseSyntax? arrow, BlockSyntax? body, bool returnsNonGeneric)
    {
        if (arrow is { Expression: AwaitExpressionSyntax arrowAwait })
        {
            return new Terminal(arrowAwait, null, arrow, true);
        }

        if (body is not { Statements.Count: > 0 } block)
        {
            return null;
        }

        var statement = block.Statements.Last();
        return GetTerminalAwait(statement, returnsNonGeneric) is { } terminalAwait
            ? new Terminal(terminalAwait, statement, block, block.Statements.Count is 1)
            : null;
    }

    private static AwaitExpressionSyntax? GetTerminalAwait(StatementSyntax statement, bool returnsNonGeneric)
    {
        return statement switch
        {
            ReturnStatementSyntax { Expression: AwaitExpressionSyntax returnAwait } => returnAwait,
            ExpressionStatementSyntax { Expression: AwaitExpressionSyntax statementAwait } when returnsNonGeneric => statementAwait,
            _ => null,
        };
    }

    private static bool HasOnlyTheTerminalAwait(SyntaxNode scope, bool terminalIsReturn)
    {
        var awaits = 0;
        var returns = 0;
        foreach (var node in scope.DescendantNodesAndSelf(static child => child is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)))
        {
            if (node is AwaitExpressionSyntax)
            {
                awaits++;
            }
            else if (node is ReturnStatementSyntax)
            {
                returns++;
            }
            else if (DisqualifiesInlining(node))
            {
                return false;
            }
        }

        return awaits is 1 && returns == (terminalIsReturn ? 1 : 0);
    }

    private static bool DisqualifiesInlining(SyntaxNode node)
    {
        return node switch
        {
            TryStatementSyntax or UsingStatementSyntax => true,
            LocalDeclarationStatementSyntax declaration => !declaration.UsingKeyword.IsKind(SyntaxKind.None),
            CommonForEachStatementSyntax forEach => !forEach.AwaitKeyword.IsKind(SyntaxKind.None),
            _ => false,
        };
    }

    private static ExpressionSyntax UnwrapOperand(SemanticModel semanticModel, ExpressionSyntax operand, CancellationToken cancellationToken)
    {
        var current = operand;
        while (current is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized.Expression;
        }

        return current is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } invocation
               && semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol method
               && IsConfigureAwait(method)
            ? access.Expression
            : current;
    }

    private static bool IsConfigureAwait(IMethodSymbol method)
    {
        var owner = method.ContainingType;
        if (string.Equals(method.Name, "ConfigureAwait", StringComparison.Ordinal))
        {
            return string.Equals(owner.Name, "Task", StringComparison.Ordinal)
                   && Namespaces.Equals(owner.ContainingNamespace, "System.Threading.Tasks");
        }

        return string.Equals(method.Name, "ConfigureAwaitRunInline", StringComparison.Ordinal)
               && string.Equals(owner.Name, "TplExtensions", StringComparison.Ordinal)
               && Namespaces.Equals(owner.ContainingNamespace, "Microsoft.VisualStudio.Threading");
    }
}
