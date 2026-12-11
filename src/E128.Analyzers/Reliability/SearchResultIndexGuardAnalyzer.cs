using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128327: A search result is used as an index or range without a miss guard. Ported
///     from Meridian.Analyzer MER0059.
/// </summary>
/// <remarks>
///     The rule follows a local declared from an integral search call. It reports an element
///     access, a range, or a slice argument that reads the local before a comparison guards
///     the miss value. A comparison or an <c lang="csharp">is</c> pattern anywhere earlier in
///     the same block clears the report. A constant pattern with the miss value or 0, and a
///     relational pattern with a non-negative constant, count as guards.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SearchResultIndexGuardAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128327";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Search result used as an index without a miss guard",
        "The search result can be -1. Check it before the index or range use.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "IndexOf, FindIndex, and BinarySearch return -1 on a miss. An unchecked use reads a wrong element or throws.");

    private static readonly ImmutableHashSet<string> SearchMethodNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "IndexOf",
        "LastIndexOf",
        "FindIndex",
        "BinarySearch");

    private static readonly ImmutableHashSet<string> SliceMethodNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Slice",
        "Substring",
        "Remove",
        "AsSpan",
        "AsMemory");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <inheritdoc />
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
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (!IsSearchCall(invocation, context))
        {
            return;
        }

        if (invocation.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator }
            || declarator.Parent is not VariableDeclarationSyntax { Parent: LocalDeclarationStatementSyntax declaration }
            || declaration.Parent is not BlockSyntax block)
        {
            return;
        }

        if (context.SemanticModel.GetDeclaredSymbol(declarator, context.CancellationToken) is not ILocalSymbol local)
        {
            return;
        }

        var startIndex = block.Statements.IndexOf(declaration) + 1;
        for (var i = startIndex; i < block.Statements.Count; i++)
        {
            foreach (var node in block.Statements[i].DescendantNodesAndSelf())
            {
                if (!IsUnguardedUse(node, local, block, context))
                {
                    continue;
                }

                context.ReportDiagnostic(Diagnostic.Create(Rule, node.GetLocation()));
            }
        }
    }

    private static bool IsUnguardedUse(
        SyntaxNode node,
        ILocalSymbol local,
        BlockSyntax block,
        SyntaxNodeAnalysisContext context)
    {
        if (!IsIndexOrRangeUse(node, local, context))
        {
            return false;
        }

        return !HasEarlierGuard(local, node, block, context);
    }

    private static bool IsIndexOrRangeUse(
        SyntaxNode node,
        ILocalSymbol local,
        SyntaxNodeAnalysisContext context)
    {
        return node switch
        {
            ElementAccessExpressionSyntax elementAccess => UsesSymbol(elementAccess.ArgumentList, local, context),
            RangeExpressionSyntax range => RangeUsesSymbol(range, local, context),
            InvocationExpressionSyntax invocation => IsSliceUse(invocation, local, context),
            _ => false
        };
    }

    private static bool IsSliceUse(
        InvocationExpressionSyntax invocation,
        ILocalSymbol local,
        SyntaxNodeAnalysisContext context)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax access
            || !SliceMethodNames.Contains(access.Name.Identifier.ValueText))
        {
            return false;
        }

        return UsesSymbol(invocation.ArgumentList, local, context);
    }

    private static bool RangeUsesSymbol(
        RangeExpressionSyntax range,
        ILocalSymbol local,
        SyntaxNodeAnalysisContext context)
    {
        return (range.LeftOperand is { } left && RefersTo(left, local, context))
            || (range.RightOperand is { } right && RefersTo(right, local, context));
    }

    private static bool UsesSymbol(
        BaseArgumentListSyntax arguments,
        ILocalSymbol local,
        SyntaxNodeAnalysisContext context)
    {
        foreach (var argument in arguments.Arguments)
        {
            if (RefersTo(argument.Expression, local, context))
            {
                return true;
            }
        }

        return false;
    }

    private static bool RefersTo(
        ExpressionSyntax expression,
        ILocalSymbol local,
        SyntaxNodeAnalysisContext context)
    {
        return expression is IdentifierNameSyntax identifier
            && SymbolEqualityComparer.Default.Equals(
                context.SemanticModel.GetSymbolInfo(identifier, context.CancellationToken).Symbol,
                local);
    }

    private static bool HasEarlierGuard(
        ILocalSymbol local,
        SyntaxNode use,
        BlockSyntax block,
        SyntaxNodeAnalysisContext context)
    {
        foreach (var node in block.DescendantNodes())
        {
            if (node.SpanStart >= use.SpanStart)
            {
                continue;
            }

            if (node is IdentifierNameSyntax identifier && IsGuardComparison(identifier, local, context))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsGuardComparison(
        IdentifierNameSyntax identifier,
        ILocalSymbol local,
        SyntaxNodeAnalysisContext context)
    {
        if (!SymbolEqualityComparer.Default.Equals(
                context.SemanticModel.GetSymbolInfo(identifier, context.CancellationToken).Symbol,
                local))
        {
            return false;
        }

        if (identifier.Parent is IsPatternExpressionSyntax isPattern
            && isPattern.Expression == identifier)
        {
            return ExcludesMissPattern(isPattern.Pattern, context);
        }

        if (identifier.Parent is not BinaryExpressionSyntax binary)
        {
            return false;
        }

        var other = binary.Left == identifier ? binary.Right : binary.Left;
        return IsComparison(binary)
            && (IsMissConstant(other) || ExcludesMissValue(binary, identifier, other, context));
    }

    private static bool ExcludesMissPattern(PatternSyntax pattern, SyntaxNodeAnalysisContext context)
    {
        if (pattern is ConstantPatternSyntax constant)
        {
            return IsMissConstant(constant.Expression);
        }

        if (pattern is not RelationalPatternSyntax relational
            || relational.OperatorToken.ValueText is not (">" or ">="))
        {
            return false;
        }

        var boundLiteral = relational.DescendantNodes().OfType<LiteralExpressionSyntax>().FirstOrDefault();
        if (boundLiteral is null)
        {
            return false;
        }

        var bound = context.SemanticModel.GetConstantValue(boundLiteral, context.CancellationToken);
        return bound.HasValue && bound.Value is int value && value >= 0;
    }

    private static bool ExcludesMissValue(
        BinaryExpressionSyntax binary,
        IdentifierNameSyntax identifier,
        ExpressionSyntax other,
        SyntaxNodeAnalysisContext context)
    {
        var op = binary.Kind();
        var identifierOnLeft = binary.Left == identifier;
        var comparesUpward = identifierOnLeft
            ? op is SyntaxKind.GreaterThanExpression or SyntaxKind.GreaterThanOrEqualExpression
            : op is SyntaxKind.LessThanExpression or SyntaxKind.LessThanOrEqualExpression;
        if (!comparesUpward)
        {
            return false;
        }

        var constant = context.SemanticModel.GetConstantValue(other, context.CancellationToken);
        if (constant.HasValue)
        {
            return constant.Value is int value && value >= 0;
        }

        return other is MemberAccessExpressionSyntax access
            && (string.Equals(access.Name.Identifier.ValueText, "Length", StringComparison.Ordinal)
                || string.Equals(access.Name.Identifier.ValueText, "Count", StringComparison.Ordinal));
    }

    private static bool IsComparison(BinaryExpressionSyntax binary)
    {
        return binary.IsKind(SyntaxKind.GreaterThanOrEqualExpression)
            || binary.IsKind(SyntaxKind.GreaterThanExpression)
            || binary.IsKind(SyntaxKind.LessThanExpression)
            || binary.IsKind(SyntaxKind.LessThanOrEqualExpression)
            || binary.IsKind(SyntaxKind.EqualsExpression)
            || binary.IsKind(SyntaxKind.NotEqualsExpression);
    }

    private static bool IsMissConstant(ExpressionSyntax expression)
    {
        if (expression is PrefixUnaryExpressionSyntax prefix
            && prefix.IsKind(SyntaxKind.UnaryMinusExpression)
            && prefix.Operand is LiteralExpressionSyntax operand
            && operand.IsKind(SyntaxKind.NumericLiteralExpression))
        {
            return string.Equals(operand.Token.ValueText, "1", StringComparison.Ordinal);
        }

        return expression is LiteralExpressionSyntax literal
            && literal.IsKind(SyntaxKind.NumericLiteralExpression)
            && string.Equals(literal.Token.ValueText, "0", StringComparison.Ordinal);
    }

    private static bool IsSearchCall(InvocationExpressionSyntax invocation, SyntaxNodeAnalysisContext context)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax access
            || !SearchMethodNames.Contains(access.Name.Identifier.ValueText))
        {
            return false;
        }

        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || method.ReturnType.SpecialType is not SpecialType.System_Int32)
        {
            return false;
        }

        var containingType = method.ContainingType;
        return containingType.SpecialType is SpecialType.System_String or SpecialType.System_Array
            || (string.Equals(containingType.Name, "List", StringComparison.Ordinal)
                && string.Equals(
                    containingType.ContainingNamespace.ToDisplayString(),
                    "System.Collections.Generic",
                    StringComparison.Ordinal));
    }
}
