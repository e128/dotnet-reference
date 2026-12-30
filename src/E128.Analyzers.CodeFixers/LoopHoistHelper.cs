using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace E128.Analyzers;

/// <summary>
///     Hoist rewrite shared by the loop-hoist code fix providers. The helper reads the loop
///     statement that the enclosing block holds, declines when the loop reassigns a value the
///     hoisted expression reads, derives a unique local name, and inserts the declaration
///     immediately before the loop.
/// </summary>
internal static class LoopHoistHelper
{
    /// <summary>
    ///     Hoists <paramref name="expression" /> into a <c lang="csharp">var</c> local declared
    ///     immediately before <paramref name="loop" />, and replaces the expression with the
    ///     local. An expression whose statement discards the result registers nothing, because
    ///     the hoisted local would be unused and the replacement would be an unused identifier
    ///     statement.
    /// </summary>
    internal static SyntaxNode? TryHoistExpression(
        SyntaxNode root,
        StatementSyntax loop,
        ExpressionSyntax expression,
        IReadOnlyList<string> baseNames,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (loop.Parent is not BlockSyntax block
            || expression.Parent is ExpressionStatementSyntax
            || CollectReadSymbols(expression, semanticModel, cancellationToken) is not { } reads
            || !IsStableAcrossIterations(loop, reads, semanticModel, cancellationToken)
            || PickName(baseNames, loop, semanticModel) is not { } name)
        {
            return null;
        }

        var declaration = CreateLocalDeclaration(name, expression)
            .WithLeadingTrivia(FixSyntax.AnchorLeadingTrivia(loop))
            .WithTrailingTrivia(SyntaxFactory.LineFeed)
            .WithAdditionalAnnotations(Formatter.Annotation);

        var newLoop = loop.ReplaceNode(
            expression,
            SyntaxFactory.IdentifierName(name).WithTriviaFrom(expression));

        return root.ReplaceNode(block, InsertBefore(block, loop, declaration, newLoop));
    }

    /// <summary>
    ///     Moves a local declaration that sits inside <paramref name="loop" /> to a position
    ///     immediately before the loop, and removes it from the loop body. The original
    ///     variable name survives. The local must not be reassigned or captured by a lambda or
    ///     local function inside the loop, or a later iteration would read a stale value.
    /// </summary>
    internal static SyntaxNode? TryHoistDeclaration(
        SyntaxNode root,
        StatementSyntax loop,
        LocalDeclarationStatementSyntax declaration,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (loop.Parent is not BlockSyntax block
            || !TryGetLocalAndInitializer(declaration, semanticModel, cancellationToken, out var local, out var initializer))
        {
            return null;
        }

        var variableName = declaration.Declaration.Variables[0].Identifier.ValueText;
        if (!IsSafeToHoist(loop, local, initializer, semanticModel, cancellationToken)
            || !IsNameFree(loop, variableName, declaration, semanticModel))
        {
            return null;
        }

        var newLoop = loop.RemoveNode(declaration, SyntaxRemoveOptions.KeepUnbalancedDirectives);
        if (newLoop is null)
        {
            return null;
        }

        var hoisted = declaration
            .WithLeadingTrivia(FixSyntax.AnchorLeadingTrivia(loop))
            .WithTrailingTrivia(SyntaxFactory.LineFeed)
            .WithAdditionalAnnotations(Formatter.Annotation);

        return root.ReplaceNode(block, InsertBefore(block, loop, hoisted, newLoop));
    }

    private static bool IsStableAcrossIterations(
        StatementSyntax loop,
        List<ISymbol> reads,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        foreach (var read in reads)
        {
            if (IsDeclaredInside(loop, read)
                || IsWrittenInside(loop, read, semanticModel, cancellationToken))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsDeclaredInside(StatementSyntax loop, ISymbol symbol)
    {
        if (symbol is not (ILocalSymbol or IParameterSymbol))
        {
            return false;
        }

        foreach (var reference in symbol.DeclaringSyntaxReferences)
        {
            if (reference.SyntaxTree == loop.SyntaxTree && loop.Span.Contains(reference.Span))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsWrittenInside(
        StatementSyntax loop,
        ISymbol symbol,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        foreach (var identifier in loop.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
        {
            if (SymbolEqualityComparer.Default.Equals(
                    semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol,
                    symbol)
                && SyntaxWriteChecks.IsWriteTarget(ClimbToAccessChainTop(identifier)))
            {
                return true;
            }
        }

        return false;
    }

    private static ExpressionSyntax ClimbToAccessChainTop(IdentifierNameSyntax identifier)
    {
        ExpressionSyntax current = identifier;

        if (current.Parent is MemberAccessExpressionSyntax named && named.Name == current)
        {
            current = named;
        }

        while (true)
        {
            var parent = current.Parent;
            if (parent is MemberAccessExpressionSyntax access && access.Expression == current)
            {
                current = access;
            }
            else if (parent is ElementAccessExpressionSyntax element && element.Expression == current)
            {
                current = element;
            }
            else
            {
                return current;
            }
        }
    }

    private static bool IsCapturedInsideNestedFunction(
        StatementSyntax loop,
        ISymbol symbol,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        foreach (var identifier in loop.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
        {
            if (SymbolEqualityComparer.Default.Equals(
                    semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol,
                    symbol)
                && SyntaxBoundary.IsInsideNestedFunction(identifier, loop))
            {
                return true;
            }
        }

        return false;
    }

    private static List<ISymbol> CollectReadSymbols(
        ExpressionSyntax expression,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var reads = new List<ISymbol>();

        foreach (var identifier in expression.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
        {
            var symbol = semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol;
            if (symbol is ILocalSymbol or IParameterSymbol or IFieldSymbol or IPropertySymbol)
            {
                reads.Add(symbol);
            }
        }

        return reads;
    }

    private static bool TryGetLocalAndInitializer(
        LocalDeclarationStatementSyntax declaration,
        SemanticModel semanticModel,
        CancellationToken cancellationToken,
        [NotNullWhen(true)] out ILocalSymbol? local,
        [NotNullWhen(true)] out ExpressionSyntax? initializer)
    {
        local = null;
        initializer = null;

        if (declaration.Declaration.Variables.Count is not 1
            || declaration.Declaration.Variables[0].Initializer?.Value is not { } declaredInitializer)
        {
            return false;
        }

        if (semanticModel.GetDeclaredSymbol(declaration.Declaration.Variables[0], cancellationToken)
            is not ILocalSymbol declaredLocal)
        {
            return false;
        }

        local = declaredLocal;
        initializer = declaredInitializer;
        return true;
    }

    private static bool IsSafeToHoist(
        StatementSyntax loop,
        ILocalSymbol local,
        ExpressionSyntax initializer,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        return CollectReadSymbols(initializer, semanticModel, cancellationToken) is { } reads
            && IsStableAcrossIterations(loop, reads, semanticModel, cancellationToken)
            && !IsWrittenInside(loop, local, semanticModel, cancellationToken)
            && !IsCapturedInsideNestedFunction(loop, local, semanticModel, cancellationToken);
    }

    private static bool IsNameFree(
        StatementSyntax loop,
        string variableName,
        LocalDeclarationStatementSyntax declaration,
        SemanticModel semanticModel)
    {
        return !CollectNames(loop, declaration.Declaration.Variables[0]).Contains(variableName)
            && semanticModel.LookupSymbols(loop.SpanStart, name: variableName).IsEmpty;
    }

    /// <summary>
    ///     Returns the first name in <paramref name="baseNames" /> that no declarator, parameter,
    ///     local function, designation, foreach variable, or catch variable in the enclosing member
    ///     uses, and that no symbol in scope at the anchor uses. Returns null when every candidate
    ///     collides.
    /// </summary>
    internal static string? PickUniqueName(
        IReadOnlyList<string> baseNames,
        SyntaxNode anchor,
        SemanticModel semanticModel)
    {
        var taken = CollectNames(anchor, exclude: null);

        foreach (var candidate in baseNames)
        {
            if (!taken.Contains(candidate)
                && semanticModel.LookupSymbols(anchor.SpanStart, name: candidate).IsEmpty)
            {
                return candidate;
            }
        }

        return null;
    }

    private static string? PickName(
        IReadOnlyList<string> baseNames,
        StatementSyntax loop,
        SemanticModel semanticModel)
    {
        return PickUniqueName(baseNames, loop, semanticModel);
    }

    private static HashSet<string> CollectNames(SyntaxNode node, SyntaxNode? exclude)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var ancestor in node.AncestorsAndSelf())
        {
            if (ancestor is not (MemberDeclarationSyntax or LocalFunctionStatementSyntax))
            {
                continue;
            }

            foreach (var descendant in ancestor.DescendantNodes())
            {
                if (!ReferenceEquals(descendant, exclude) && DeclaredName(descendant) is { } name)
                {
                    taken.Add(name);
                }
            }

            break;
        }

        return taken;
    }

    private static string? DeclaredName(SyntaxNode node)
    {
        return node switch
        {
            VariableDeclaratorSyntax declarator => declarator.Identifier.ValueText,
            ParameterSyntax parameter => parameter.Identifier.ValueText,
            LocalFunctionStatementSyntax function => function.Identifier.ValueText,
            SingleVariableDesignationSyntax designation => designation.Identifier.ValueText,
            ForEachStatementSyntax forEach => forEach.Identifier.ValueText,
            CatchDeclarationSyntax catchDeclaration => catchDeclaration.Identifier.ValueText,
            _ => null,
        };
    }

    private static LocalDeclarationStatementSyntax CreateLocalDeclaration(
        string name,
        ExpressionSyntax expression)
    {
        return SyntaxFactory
            .LocalDeclarationStatement(
                SyntaxFactory.VariableDeclaration(SyntaxFactory.IdentifierName("var"))
                    .WithVariables(
                        SyntaxFactory.SingletonSeparatedList(
                            SyntaxFactory.VariableDeclarator(SyntaxFactory.Identifier(name))
                                .WithInitializer(SyntaxFactory.EqualsValueClause(expression.WithoutTrivia())))));
    }

    private static BlockSyntax InsertBefore(
        BlockSyntax block,
        StatementSyntax loop,
        StatementSyntax declaration,
        StatementSyntax newLoop)
    {
        var statements = new List<StatementSyntax>(block.Statements.Count + 1);

        foreach (var statement in block.Statements)
        {
            if (statement == loop)
            {
                statements.Add(declaration);
                statements.Add(newLoop);
            }
            else
            {
                statements.Add(statement);
            }
        }

        return block.WithStatements(SyntaxFactory.List(statements));
    }
}
