using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128417: Reports a <c lang="csharp">while</c> loop that counts the equal prefix of two
///     sequences one element at a time. <c lang="csharp">MemoryExtensions.CommonPrefixLength</c>
///     computes the count on the vector path.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CommonPrefixLengthLoopAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128417";

    internal const string MemoryExtensionsMetadataName = "System.MemoryExtensions";

    internal const string CommonPrefixLengthName = "CommonPrefixLength";

    private const int ExpectedConjunctCount = 3;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Use CommonPrefixLength instead of a prefix-count loop",
        "This loop reimplements MemoryExtensions.CommonPrefixLength. The span method is vectorized.",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "The loop compares one element per iteration and checks both bounds on every step. " +
        "CommonPrefixLength reads the spans in vector-width blocks.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeWhile, SyntaxKind.WhileStatement);
    }

    private static void AnalyzeWhile(SyntaxNodeAnalysisContext context)
    {
        var whileStatement = (WhileStatementSyntax)context.Node;
        if (TryMatch(whileStatement, context.SemanticModel, context.CancellationToken) is null)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, whileStatement.GetLocation()));
    }

    internal static PrefixMatch? TryMatch(
        WhileStatementSyntax whileStatement,
        SemanticModel semanticModel,
        System.Threading.CancellationToken cancellationToken)
    {
        var conjuncts = new List<ExpressionSyntax>();
        CollectConjuncts(whileStatement.Condition, conjuncts);
        if (conjuncts.Count is not ExpectedConjunctCount)
        {
            return null;
        }

        return TryMatchConjuncts(conjuncts, whileStatement, semanticModel, cancellationToken);
    }

    internal static bool HasRemedy(Compilation compilation)
    {
        foreach (var type in MetadataTypes.Find(compilation, MemoryExtensionsMetadataName))
        {
            foreach (var member in type.GetMembers(CommonPrefixLengthName))
            {
                if (member is IMethodSymbol)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static PrefixMatch? TryMatchConjuncts(
        List<ExpressionSyntax> conjuncts,
        WhileStatementSyntax whileStatement,
        SemanticModel semanticModel,
        System.Threading.CancellationToken cancellationToken)
    {
        if (TryGetEquality(conjuncts) is not { } equality)
        {
            return null;
        }

        var (indexName, left, right) = equality;
        if (!HasBounds(conjuncts, indexName, left, right)
            || !IsIncrementBody(whileStatement.Statement, indexName)
            || !IsZeroInitializedLocalIndex(whileStatement.Condition, indexName, semanticModel, cancellationToken))
        {
            return null;
        }

        return TryGetSharedSliceableElement(
                left,
                right,
                semanticModel,
                cancellationToken,
                out var leftIsString,
                out var rightIsString)
            ? new PrefixMatch(indexName, left, right, leftIsString, rightIsString)
            : null;
    }

    private static (string IndexName, ExpressionSyntax Left, ExpressionSyntax Right)? TryGetEquality(
        List<ExpressionSyntax> conjuncts)
    {
        foreach (var conjunct in conjuncts)
        {
            if (conjunct is not BinaryExpressionSyntax binary || !binary.IsKind(SyntaxKind.EqualsExpression))
            {
                continue;
            }

            if (!TryGetElement(binary.Left, out var left, out var leftIndex)
                || !TryGetElement(binary.Right, out var right, out var rightIndex)
                || !string.Equals(leftIndex, rightIndex, StringComparison.Ordinal))
            {
                return null;
            }

            return (leftIndex, left, right);
        }

        return null;
    }

    private static void CollectConjuncts(ExpressionSyntax condition, List<ExpressionSyntax> conjuncts)
    {
        var pending = new Stack<ExpressionSyntax>();
        pending.Push(condition);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (current is BinaryExpressionSyntax binary && binary.IsKind(SyntaxKind.LogicalAndExpression))
            {
                pending.Push(binary.Right);
                pending.Push(binary.Left);
                continue;
            }

            conjuncts.Add(current);
        }
    }

    private static bool HasBounds(
        List<ExpressionSyntax> conjuncts,
        string indexName,
        ExpressionSyntax left,
        ExpressionSyntax right)
    {
        var leftBound = false;
        var rightBound = false;
        foreach (var conjunct in conjuncts)
        {
            if (conjunct is not BinaryExpressionSyntax binary || !binary.IsKind(SyntaxKind.LessThanExpression))
            {
                continue;
            }

            if (binary.Left is not IdentifierNameSyntax identifier
                || !string.Equals(identifier.Identifier.ValueText, indexName, StringComparison.Ordinal)
                || binary.Right is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Length" } length)
            {
                continue;
            }

            leftBound |= SyntaxFactory.AreEquivalent(length.Expression, left);
            rightBound |= SyntaxFactory.AreEquivalent(length.Expression, right);
        }

        return leftBound && rightBound;
    }

    private static bool TryGetElement(
        ExpressionSyntax expression,
        [NotNullWhen(true)] out ExpressionSyntax? receiver,
        out string indexName)
    {
        receiver = null;
        indexName = string.Empty;
        if (expression is not ElementAccessExpressionSyntax { ArgumentList.Arguments.Count: 1 } elementAccess
            || elementAccess.ArgumentList.Arguments[0].Expression is not IdentifierNameSyntax identifier)
        {
            return false;
        }

        receiver = elementAccess.Expression;
        indexName = identifier.Identifier.ValueText;
        return true;
    }

    private static bool IsIncrementBody(StatementSyntax statement, string indexName)
    {
        var single = statement is BlockSyntax { Statements.Count: 1 } block ? block.Statements[0] : statement;
        return single is ExpressionStatementSyntax { Expression: { } expression }
               && IsIncrement(expression, indexName);
    }

    private static bool IsIncrement(ExpressionSyntax expression, string indexName)
    {
        return IsUnaryIncrement(expression, indexName) || IsAssignmentIncrement(expression, indexName);
    }

    private static bool IsUnaryIncrement(ExpressionSyntax expression, string indexName)
    {
        return expression switch
        {
            PostfixUnaryExpressionSyntax postfix when postfix.IsKind(SyntaxKind.PostIncrementExpression)
                => IsIndex(postfix.Operand, indexName),
            PrefixUnaryExpressionSyntax prefix when prefix.IsKind(SyntaxKind.PreIncrementExpression)
                => IsIndex(prefix.Operand, indexName),
            _ => false
        };
    }

    private static bool IsAssignmentIncrement(ExpressionSyntax expression, string indexName)
    {
        if (expression is not AssignmentExpressionSyntax assignment)
        {
            return false;
        }

        if (assignment.IsKind(SyntaxKind.AddAssignmentExpression))
        {
            return IsIndex(assignment.Left, indexName) && IsOne(assignment.Right);
        }

        return assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
               && assignment.Right is BinaryExpressionSyntax binary
               && binary.IsKind(SyntaxKind.AddExpression)
               && IsIndex(assignment.Left, indexName)
               && IsIndex(binary.Left, indexName)
               && IsOne(binary.Right);
    }

    private static bool IsIndex(ExpressionSyntax expression, string indexName)
    {
        return expression is IdentifierNameSyntax identifier
               && string.Equals(identifier.Identifier.ValueText, indexName, StringComparison.Ordinal);
    }

    private static bool IsOne(ExpressionSyntax expression)
    {
        return expression is LiteralExpressionSyntax literal
               && literal.IsKind(SyntaxKind.NumericLiteralExpression)
               && string.Equals(literal.Token.ValueText, "1", StringComparison.Ordinal);
    }

    private static bool IsZeroInitializedLocalIndex(
        ExpressionSyntax condition,
        string indexName,
        SemanticModel semanticModel,
        System.Threading.CancellationToken cancellationToken)
    {
        foreach (var node in condition.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (!string.Equals(node.Identifier.ValueText, indexName, StringComparison.Ordinal))
            {
                continue;
            }

            return semanticModel.GetSymbolInfo(node, cancellationToken).Symbol is ILocalSymbol local
                   && HasZeroInitializer(local, semanticModel, cancellationToken);
        }

        return false;
    }

    private static bool HasZeroInitializer(
        ILocalSymbol local,
        SemanticModel semanticModel,
        System.Threading.CancellationToken cancellationToken)
    {
        foreach (var syntax in local.DeclaringSyntaxReferences.Select(
                     reference => reference.GetSyntax(cancellationToken)))
        {
            if (syntax is VariableDeclaratorSyntax { Initializer.Value: { } initializer }
                && semanticModel.GetConstantValue(initializer, cancellationToken) is { HasValue: true } constant
                && NumericValue.TryGetDouble(constant.Value, out var value)
                && value is 0d)
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryGetSharedSliceableElement(
        ExpressionSyntax left,
        ExpressionSyntax right,
        SemanticModel semanticModel,
        System.Threading.CancellationToken cancellationToken,
        out bool leftIsString,
        out bool rightIsString)
    {
        leftIsString = false;
        rightIsString = false;

        return TryGetSliceableElement(
                   left,
                   semanticModel,
                   cancellationToken,
                   out var leftElement,
                   out leftIsString)
               && TryGetSliceableElement(
                   right,
                   semanticModel,
                   cancellationToken,
                   out var rightElement,
                   out rightIsString)
               && SymbolEqualityComparer.Default.Equals(leftElement, rightElement);
    }

    private static bool TryGetSliceableElement(
        ExpressionSyntax receiver,
        SemanticModel semanticModel,
        System.Threading.CancellationToken cancellationToken,
        out ITypeSymbol? element,
        out bool isString)
    {
        element = null;
        isString = false;

        if (semanticModel.GetTypeInfo(receiver, cancellationToken).Type is not { } type)
        {
            return false;
        }

        if (type is IArrayTypeSymbol { Rank: 1 } array)
        {
            element = array.ElementType;
            return true;
        }

        if (type.SpecialType is SpecialType.System_String)
        {
            element = semanticModel.Compilation.GetSpecialType(SpecialType.System_Char);
            isString = true;
            return true;
        }

        if (type is not INamedTypeSymbol named || !IsSpanType(named, semanticModel.Compilation))
        {
            return false;
        }

        element = named.TypeArguments[0];
        return true;
    }

    private static bool IsSpanType(INamedTypeSymbol named, Compilation compilation)
    {
        var span = compilation.GetTypeByMetadataName("System.Span`1");
        var readOnlySpan = compilation.GetTypeByMetadataName("System.ReadOnlySpan`1");
        return SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, span)
               || SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, readOnlySpan);
    }

    internal sealed class PrefixMatch(
        string indexName,
        ExpressionSyntax left,
        ExpressionSyntax right,
        bool leftIsString,
        bool rightIsString)
    {
        public string IndexName { get; } = indexName;

        public ExpressionSyntax Left { get; } = left;

        public ExpressionSyntax Right { get; } = right;

        public bool LeftIsString { get; } = leftIsString;

        public bool RightIsString { get; } = rightIsString;
    }
}
