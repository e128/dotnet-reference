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
    private const int MaxCharCode = char.MaxValue;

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
        if (forStatement.Parent is not BlockSyntax block
            || !TryGetLoopShape(forStatement, semanticModel, cancellationToken, out var shape)
            || !TryGetFollowingReturn(forStatement, block, out var at)
            || GetSingleIf(shape.Body) is not { Else: null } ifStatement
            || !ReturnsIndex(ifStatement.Statement, shape.Index))
        {
            return null;
        }

        var context = new SearchContext(
            shape.Index,
            shape.BoundOwner,
            block,
            at,
            semanticModel,
            shape.LoopVariable,
            cancellationToken);
        return TryMatchCondition(ifStatement.Condition, context);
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

    private static bool TryGetLoopShape(
        ForStatementSyntax forStatement,
        SemanticModel semanticModel,
        System.Threading.CancellationToken cancellationToken,
        [NotNullWhen(true)] out LoopShape? shape)
    {
        shape = null;
        if (!IndexedForLoop.TryMatch(forStatement, out var index, out var boundOwner, out var body)
            || boundOwner is null
            || forStatement.Declaration is not { Variables.Count: 1 } declaration
            || semanticModel.GetDeclaredSymbol(declaration.Variables[0], cancellationToken) is not ILocalSymbol loopVariable)
        {
            return false;
        }

        shape = new LoopShape(index, boundOwner, body, loopVariable);
        return true;
    }

    private static bool TryGetFollowingReturn(
        ForStatementSyntax forStatement,
        BlockSyntax block,
        out int at)
    {
        at = block.Statements.IndexOf(forStatement);
        return at >= 0
               && at + 1 < block.Statements.Count
               && IsReturnMinusOne(block.Statements[at + 1]);
    }

    private static SearchMatch? TryMatchCondition(ExpressionSyntax condition, SearchContext context)
    {
        if (TryGetWhiteSpaceReceiver(
                condition,
                context.Index,
                context.SemanticModel,
                context.CancellationToken,
                out var receiver)
            && SyntaxFactory.AreEquivalent(receiver, context.BoundOwner)
            && IsCharSequence(receiver, context.SemanticModel, context.CancellationToken))
        {
            return new SearchMatch(
                SearchKind.WhiteSpace,
                context.BoundOwner,
                null,
                null,
                context.Block,
                context.At);
        }

        return TryMatchRangeArm(condition, context);
    }

    private static SearchMatch? TryMatchRangeArm(ExpressionSyntax condition, SearchContext context)
    {
        return TryMatchRangeCondition(condition, context.Index, out var rangeReceiver, out var low, out var high)
               && rangeReceiver is not null
               && low is not null
               && high is not null
               && SyntaxFactory.AreEquivalent(rangeReceiver, context.BoundOwner)
               && IsCharSequence(rangeReceiver, context.SemanticModel, context.CancellationToken)
               && IsSafeRangeBound(low, context.SemanticModel, context.LoopVariable, context.CancellationToken)
               && IsSafeRangeBound(high, context.SemanticModel, context.LoopVariable, context.CancellationToken)
            ? new SearchMatch(SearchKind.Range, context.BoundOwner, low, high, context.Block, context.At)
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

    private static bool TryGetWhiteSpaceReceiver(
        ExpressionSyntax condition,
        string index,
        SemanticModel semanticModel,
        System.Threading.CancellationToken cancellationToken,
        [NotNullWhen(true)] out ExpressionSyntax? receiver)
    {
        receiver = null;
        if (ExpressionUnwrapper.Parentheses(condition) is not PrefixUnaryExpressionSyntax negation
            || !negation.IsKind(SyntaxKind.LogicalNotExpression)
            || ExpressionUnwrapper.Parentheses(negation.Operand) is not InvocationExpressionSyntax invocation
            || invocation.ArgumentList.Arguments.Count is not 1
            || semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method
            || !method.IsStatic
            || !string.Equals(method.Name, "IsWhiteSpace", StringComparison.Ordinal)
            || !MetadataTypes.Contains(
                MetadataTypes.Find(semanticModel.Compilation, CharMetadataName),
                method.ContainingType))
        {
            return false;
        }

        return TryGetElement(
            ExpressionUnwrapper.Parentheses(invocation.ArgumentList.Arguments[0].Expression),
            index,
            out receiver);
    }

    private static bool IsSafeRangeBound(
        ExpressionSyntax bound,
        SemanticModel semanticModel,
        ILocalSymbol loopVariable,
        System.Threading.CancellationToken cancellationToken)
    {
        var type = semanticModel.GetTypeInfo(bound, cancellationToken).Type;
        if (type?.SpecialType is SpecialType.System_Char)
        {
            return IsMovableBoundExpression(bound, semanticModel, loopVariable, cancellationToken);
        }

        return type?.SpecialType is SpecialType.System_Int32
               && semanticModel.GetConstantValue(bound, cancellationToken) is { HasValue: true, Value: int value }
               && value is >= 0 and <= MaxCharCode;
    }

    private static bool IsMovableBoundExpression(
        ExpressionSyntax expression,
        SemanticModel semanticModel,
        ILocalSymbol loopVariable,
        System.Threading.CancellationToken cancellationToken)
    {
        var value = ExpressionUnwrapper.Parentheses(expression);
        return value switch
        {
            LiteralExpressionSyntax => true,
            ThisExpressionSyntax or BaseExpressionSyntax => true,
            IdentifierNameSyntax identifier => IsMovableBoundIdentifier(
                identifier,
                semanticModel,
                loopVariable,
                cancellationToken),
            MemberAccessExpressionSyntax access => IsMovableBoundAccess(
                access,
                semanticModel,
                loopVariable,
                cancellationToken),
            CastExpressionSyntax cast => IsMovableBoundCast(cast, semanticModel, loopVariable, cancellationToken),
            _ => false
        };
    }

    private static bool IsMovableBoundIdentifier(
        IdentifierNameSyntax identifier,
        SemanticModel semanticModel,
        ILocalSymbol loopVariable,
        System.Threading.CancellationToken cancellationToken)
    {
        return IsMovableBoundSymbol(
            semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol,
            loopVariable);
    }

    private static bool IsMovableBoundAccess(
        MemberAccessExpressionSyntax access,
        SemanticModel semanticModel,
        ILocalSymbol loopVariable,
        System.Threading.CancellationToken cancellationToken)
    {
        return access.IsKind(SyntaxKind.SimpleMemberAccessExpression)
               && IsMovableBoundSymbol(
                   semanticModel.GetSymbolInfo(access, cancellationToken).Symbol,
                   loopVariable)
               && IsMovableBoundExpression(access.Expression, semanticModel, loopVariable, cancellationToken);
    }

    private static bool IsMovableBoundCast(
        CastExpressionSyntax cast,
        SemanticModel semanticModel,
        ILocalSymbol loopVariable,
        System.Threading.CancellationToken cancellationToken)
    {
        return IsCharCast(cast)
               && IsMovableBoundExpression(cast.Expression, semanticModel, loopVariable, cancellationToken);
    }

    private static bool IsCharCast(CastExpressionSyntax cast)
    {
        return cast.Type is PredefinedTypeSyntax predefined
               && predefined.Keyword.IsKind(SyntaxKind.CharKeyword);
    }

    private static bool IsMovableBoundSymbol(ISymbol? symbol, ILocalSymbol loopVariable)
    {
        if (symbol is null || SymbolEqualityComparer.Default.Equals(symbol, loopVariable))
        {
            return false;
        }

        return symbol is ILocalSymbol or IParameterSymbol or IFieldSymbol or INamedTypeSymbol;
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

    private sealed class LoopShape(
        string index,
        ExpressionSyntax boundOwner,
        StatementSyntax body,
        ILocalSymbol loopVariable)
    {
        public string Index { get; } = index;

        public ExpressionSyntax BoundOwner { get; } = boundOwner;

        public StatementSyntax Body { get; } = body;

        public ILocalSymbol LoopVariable { get; } = loopVariable;
    }

    private sealed class SearchContext(
        string index,
        ExpressionSyntax boundOwner,
        BlockSyntax block,
        int at,
        SemanticModel semanticModel,
        ILocalSymbol loopVariable,
        System.Threading.CancellationToken cancellationToken)
    {
        public string Index { get; } = index;

        public ExpressionSyntax BoundOwner { get; } = boundOwner;

        public BlockSyntax Block { get; } = block;

        public int At { get; } = at;

        public SemanticModel SemanticModel { get; } = semanticModel;

        public System.Threading.CancellationToken CancellationToken { get; } = cancellationToken;

        public ILocalSymbol LoopVariable { get; } = loopVariable;
    }
}
