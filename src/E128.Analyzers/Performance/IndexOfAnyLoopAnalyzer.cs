using System;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128418: Reports a <c lang="csharp">for</c> loop that returns the first index of a character
///     range or the first non whitespace character. The <c lang="csharp">MemoryExtensions</c>
///     search methods scan the span on the vector path.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class IndexOfAnyLoopAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128418";

    internal const string MemoryExtensionsMetadataName = "System.MemoryExtensions";

    internal const string IndexOfAnyInRangeName = "IndexOfAnyInRange";

    internal const string IndexOfAnyExceptWhiteSpaceName = "IndexOfAnyExceptWhiteSpace";

    private const string CharMetadataName = "System.Char";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Use a MemoryExtensions search instead of a first-match loop",
        "This loop reimplements {0}. The span method is vectorized.",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "The loop inspects one character per iteration. IndexOfAnyInRange and " +
        "IndexOfAnyExceptWhiteSpace scan the span in vector-width blocks.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeFor, SyntaxKind.ForStatement);
    }

    private static void AnalyzeFor(SyntaxNodeAnalysisContext context)
    {
        var forStatement = (ForStatementSyntax)context.Node;
        if (TryMatch(forStatement, context.SemanticModel, context.CancellationToken) is not { } match)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, forStatement.GetLocation(), match.RemedyName));
    }

    internal static SearchMatch? TryMatch(
        ForStatementSyntax forStatement,
        SemanticModel semanticModel,
        System.Threading.CancellationToken cancellationToken)
    {
        if (!IndexedForLoop.TryMatch(forStatement, out var index, out var boundOwner, out var body)
            || boundOwner is null
            || forStatement.Parent is not BlockSyntax block)
        {
            return null;
        }

        var at = block.Statements.IndexOf(forStatement);
        if (at < 0 || at + 1 >= block.Statements.Count || !IsReturnMinusOne(block.Statements[at + 1]))
        {
            return null;
        }

        if (GetSingleIf(body) is not { } ifStatement
            || ifStatement.Else is not null
            || !ReturnsIndex(ifStatement.Statement, index))
        {
            return null;
        }

        return TryMatchCondition(ifStatement.Condition, index, boundOwner, block, at, semanticModel, cancellationToken);
    }

    internal static bool HasRemedy(Compilation compilation, string remedyName)
    {
        foreach (var type in MetadataTypes.Find(compilation, MemoryExtensionsMetadataName))
        {
            foreach (var member in type.GetMembers(remedyName))
            {
                if (member is IMethodSymbol)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static SearchMatch? TryMatchCondition(
        ExpressionSyntax condition,
        string index,
        ExpressionSyntax boundOwner,
        BlockSyntax block,
        int at,
        SemanticModel semanticModel,
        System.Threading.CancellationToken cancellationToken)
    {
        if (TryGetElementAccess(condition, index, out var receiver)
            && IsNegatedIsWhiteSpace(condition, semanticModel, cancellationToken)
            && SyntaxFactory.AreEquivalent(receiver, boundOwner)
            && IsCharSequence(receiver, semanticModel, cancellationToken))
        {
            return new SearchMatch(SearchKind.WhiteSpace, boundOwner, null, null, block, at);
        }

        return TryMatchRangeArm(condition, index, boundOwner, block, at, semanticModel, cancellationToken);
    }

    private static SearchMatch? TryMatchRangeArm(
        ExpressionSyntax condition,
        string index,
        ExpressionSyntax boundOwner,
        BlockSyntax block,
        int at,
        SemanticModel semanticModel,
        System.Threading.CancellationToken cancellationToken)
    {
        return TryMatchRangeCondition(condition, index, out var rangeReceiver, out var low, out var high)
               && rangeReceiver is not null
               && SyntaxFactory.AreEquivalent(rangeReceiver, boundOwner)
               && IsCharSequence(rangeReceiver, semanticModel, cancellationToken)
            ? new SearchMatch(SearchKind.Range, boundOwner, low, high, block, at)
            : null;
    }

    private static bool IsCharSequence(
        ExpressionSyntax receiver,
        SemanticModel semanticModel,
        System.Threading.CancellationToken cancellationToken)
    {
        var type = semanticModel.GetTypeInfo(receiver, cancellationToken).Type;
        if (type is null)
        {
            return false;
        }

        if (type.SpecialType is SpecialType.System_String)
        {
            return true;
        }

        if (type is IArrayTypeSymbol array)
        {
            return array.ElementType.SpecialType is SpecialType.System_Char;
        }

        return type is INamedTypeSymbol named
               && (string.Equals(named.MetadataName, "Span`1", StringComparison.Ordinal)
                   || string.Equals(named.MetadataName, "ReadOnlySpan`1", StringComparison.Ordinal))
               && named.TypeArguments.Length is 1
               && named.TypeArguments[0].SpecialType is SpecialType.System_Char;
    }

    private static bool IsNegatedIsWhiteSpace(
        ExpressionSyntax condition,
        SemanticModel semanticModel,
        System.Threading.CancellationToken cancellationToken)
    {
        return condition is PrefixUnaryExpressionSyntax negation
               && negation.IsKind(SyntaxKind.LogicalNotExpression)
               && negation.Operand is InvocationExpressionSyntax invocation
               && semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol method
               && string.Equals(method.Name, "IsWhiteSpace", StringComparison.Ordinal)
               && MetadataTypes.Contains(
                   MetadataTypes.Find(semanticModel.Compilation, CharMetadataName),
                   method.ContainingType);
    }

    private static bool TryMatchRangeCondition(
        ExpressionSyntax condition,
        string index,
        out ExpressionSyntax? receiver,
        out ExpressionSyntax? low,
        out ExpressionSyntax? high)
    {
        receiver = null;
        low = null;
        high = null;

        if (condition is BinaryExpressionSyntax and
            && and.IsKind(SyntaxKind.LogicalAndExpression)
            && TryGetRangeBinary(and, index, out receiver, out low, out high))
        {
            return true;
        }

        return condition is IsPatternExpressionSyntax { Expression: { } subject, Pattern: { } pattern }
               && TryGetElement(subject, index, out receiver)
               && TryGetRangePattern(pattern, out low, out high);
    }

    private static bool TryGetRangeBinary(
        BinaryExpressionSyntax and,
        string index,
        out ExpressionSyntax? receiver,
        out ExpressionSyntax? low,
        out ExpressionSyntax? high)
    {
        receiver = null;
        low = null;
        high = null;
        return TryGetRangeSide(and.Left, index, true, out receiver, out low)
               && TryGetRangeSide(and.Right, index, false, out var upperReceiver, out high)
               && SyntaxFactory.AreEquivalent(receiver, upperReceiver);
    }

    private static bool TryGetRangeSide(
        ExpressionSyntax side,
        string index,
        bool isLow,
        out ExpressionSyntax? receiver,
        out ExpressionSyntax? bound)
    {
        receiver = null;
        bound = null;
        if (side is not BinaryExpressionSyntax comparison
            || !TryGetElement(comparison.Left, index, out receiver))
        {
            return false;
        }

        var kind = isLow ? SyntaxKind.GreaterThanOrEqualExpression : SyntaxKind.LessThanOrEqualExpression;
        if (!comparison.IsKind(kind))
        {
            return false;
        }

        bound = comparison.Right;
        return true;
    }

    private static bool TryGetRangePattern(
        PatternSyntax pattern,
        out ExpressionSyntax? low,
        out ExpressionSyntax? high)
    {
        low = null;
        high = null;
        if (pattern is not BinaryPatternSyntax { OperatorToken.ValueText: "and" } binary)
        {
            return false;
        }

        return TryGetRelational(binary.Left, SyntaxKind.GreaterThanEqualsToken, out low)
               && TryGetRelational(binary.Right, SyntaxKind.LessThanEqualsToken, out high);
    }

    private static bool TryGetRelational(PatternSyntax pattern, SyntaxKind kind, out ExpressionSyntax? bound)
    {
        bound = pattern is RelationalPatternSyntax relational && relational.OperatorToken.IsKind(kind)
            ? relational.Expression
            : null;
        return bound is not null;
    }

    private static bool TryGetElementAccess(
        ExpressionSyntax condition,
        string index,
        [NotNullWhen(true)] out ExpressionSyntax? receiver)
    {
        receiver = null;
        foreach (var node in condition.DescendantNodesAndSelf())
        {
            if (node is ElementAccessExpressionSyntax elementAccess
                && TryGetElement(elementAccess, index, out receiver))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryGetElement(
        ExpressionSyntax expression,
        string index,
        [NotNullWhen(true)] out ExpressionSyntax? receiver)
    {
        receiver = null;
        if (expression is not ElementAccessExpressionSyntax { ArgumentList.Arguments.Count: 1 } elementAccess
            || elementAccess.ArgumentList.Arguments[0].Expression is not IdentifierNameSyntax identifier
            || !string.Equals(identifier.Identifier.ValueText, index, StringComparison.Ordinal))
        {
            return false;
        }

        receiver = elementAccess.Expression;
        return true;
    }

    private static IfStatementSyntax? GetSingleIf(StatementSyntax body)
    {
        var single = body is BlockSyntax { Statements.Count: 1 } block ? block.Statements[0] : body;
        return single as IfStatementSyntax;
    }

    private static bool ReturnsIndex(StatementSyntax statement, string index)
    {
        var single = statement is BlockSyntax { Statements.Count: 1 } block ? block.Statements[0] : statement;
        return single is ReturnStatementSyntax { Expression: IdentifierNameSyntax identifier }
               && string.Equals(identifier.Identifier.ValueText, index, StringComparison.Ordinal);
    }

    private static bool IsReturnMinusOne(StatementSyntax statement)
    {
        return statement is ReturnStatementSyntax returnStatement
               && returnStatement.Expression is PrefixUnaryExpressionSyntax negation
               && negation.IsKind(SyntaxKind.UnaryMinusExpression)
               && negation.Operand is LiteralExpressionSyntax literal
               && string.Equals(literal.Token.ValueText, "1", StringComparison.Ordinal);
    }

    internal enum SearchKind
    {
        WhiteSpace = 0,

        Range = 1
    }

    internal sealed class SearchMatch(
        SearchKind kind,
        ExpressionSyntax receiver,
        ExpressionSyntax? low,
        ExpressionSyntax? high,
        BlockSyntax? block,
        int statementIndex)
    {
        public SearchKind Kind { get; } = kind;

        public ExpressionSyntax Receiver { get; } = receiver;

        public ExpressionSyntax? Low { get; } = low;

        public ExpressionSyntax? High { get; } = high;

        public BlockSyntax? Block { get; } = block;

        public int StatementIndex { get; } = statementIndex;

        public string RemedyName => Kind is SearchKind.WhiteSpace ? IndexOfAnyExceptWhiteSpaceName : IndexOfAnyInRangeName;
    }
}
