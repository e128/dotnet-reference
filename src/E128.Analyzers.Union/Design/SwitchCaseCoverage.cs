using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace E128.Analyzers.Design;

/// <summary>
///     Reads the case types that a switch expression or switch statement covers. The union and
///     closed-hierarchy rules share the walk, so the analyzer and the E128220 fixer agree on
///     which arms prove coverage.
/// </summary>
internal static class SwitchCaseCoverage
{
    internal static bool TryFindMissing(
        SyntaxNode switchNode,
        ImmutableArray<ITypeSymbol> caseTypes,
        SemanticModel model,
        CancellationToken cancellationToken,
        out ImmutableArray<ITypeSymbol> missing)
    {
        missing = [];
        var covered = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        if (!TryCollectCovered(switchNode, covered, model, cancellationToken))
        {
            return false;
        }

        missing = [.. caseTypes.Where(caseType => !IsCovered(caseType, covered))];
        return true;
    }

    private static bool IsCovered(ITypeSymbol caseType, HashSet<ITypeSymbol> covered)
    {
        for (var current = caseType; current is not null; current = current.BaseType)
        {
            if (covered.Contains(current))
            {
                return true;
            }
        }

        foreach (var @interface in caseType.AllInterfaces)
        {
            if (covered.Contains(@interface))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryCollectCovered(
        SyntaxNode switchNode,
        HashSet<ITypeSymbol> covered,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (switchNode is SwitchExpressionSyntax switchExpression)
        {
            foreach (var arm in switchExpression.Arms)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (arm.WhenClause is null
                    && !TryAddPattern(arm.Pattern, covered, model, cancellationToken))
                {
                    return false;
                }
            }

            return true;
        }

        if (switchNode is not SwitchStatementSyntax switchStatement)
        {
            return false;
        }

        foreach (var section in switchStatement.Sections)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var label in section.Labels)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!TryAddLabel(label, covered, model, cancellationToken))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool TryAddLabel(
        SwitchLabelSyntax label,
        HashSet<ITypeSymbol> covered,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (label is CasePatternSwitchLabelSyntax typed)
        {
            return typed.WhenClause is not null || TryAddPattern(typed.Pattern, covered, model, cancellationToken);
        }

        return label is not CaseSwitchLabelSyntax constant
               || TryAddConstant(constant.Value, covered, model, cancellationToken);
    }

    private static bool TryAddPattern(
        PatternSyntax pattern,
        HashSet<ITypeSymbol> covered,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        var pending = new Stack<PatternSyntax>();
        pending.Push(pattern);
        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            switch (pending.Pop())
            {
                case DiscardPatternSyntax:
                    break;
                case ParenthesizedPatternSyntax parenthesized:
                    pending.Push(parenthesized.Pattern);
                    break;
                case BinaryPatternSyntax binary when binary.IsKind(SyntaxKind.OrPattern):
                    pending.Push(binary.Left);
                    pending.Push(binary.Right);
                    break;
                case TypePatternSyntax typePattern:
                    if (!TryAddType(typePattern.Type, covered, model, cancellationToken))
                    {
                        return false;
                    }

                    break;
                case DeclarationPatternSyntax declaration:
                    if (!TryAddType(declaration.Type, covered, model, cancellationToken))
                    {
                        return false;
                    }

                    break;
                case ConstantPatternSyntax constant:
                    if (!TryAddConstant(constant.Expression, covered, model, cancellationToken))
                    {
                        return false;
                    }

                    break;
                default:
                    return false;
            }
        }

        return true;
    }

    private static bool TryAddType(
        TypeSyntax type,
        HashSet<ITypeSymbol> covered,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (model.GetTypeInfo(type, cancellationToken).Type is not { } symbol)
        {
            return true;
        }

        _ = covered.Add(symbol);
        return true;
    }

    private static bool TryAddConstant(
        ExpressionSyntax expression,
        HashSet<ITypeSymbol> covered,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (model.GetSymbolInfo(expression, cancellationToken).Symbol is not ITypeSymbol symbol)
        {
            return true;
        }

        _ = covered.Add(symbol);
        return true;
    }
}
