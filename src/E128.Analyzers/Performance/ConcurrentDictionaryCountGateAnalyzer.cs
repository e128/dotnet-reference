using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128430: Reports a <c lang="csharp">Count</c> or <c lang="csharp">IsEmpty</c> gate combined with
///     <c lang="csharp">TryGetValue</c> on the same concurrent dictionary in one condition.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ConcurrentDictionaryCountGateAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128430";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Concurrent dictionary count gate before TryGetValue is redundant",
        "Drop the Count or IsEmpty gate and keep TryGetValue",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "Count and IsEmpty acquire every bucket lock. TryGetValue already reports a missing key.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            var dictionaryType = start.Compilation.GetTypeByMetadataName(
                "System.Collections.Concurrent.ConcurrentDictionary`2");
            if (dictionaryType is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeAnd(nodeContext, dictionaryType),
                SyntaxKind.LogicalAndExpression);
        });
    }

    internal static void FlattenAnd(ExpressionSyntax expression, List<ExpressionSyntax> operands)
    {
        var pending = new Stack<ExpressionSyntax>();
        pending.Push(expression);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (current is BinaryExpressionSyntax binary && binary.IsKind(SyntaxKind.LogicalAndExpression))
            {
                pending.Push(binary.Right);
                pending.Push(binary.Left);
            }
            else
            {
                operands.Add(current);
            }
        }
    }

    private static void AnalyzeAnd(SyntaxNodeAnalysisContext context, INamedTypeSymbol dictionaryType)
    {
        var node = (BinaryExpressionSyntax)context.Node;
        if (IsNestedAnd(node))
        {
            return;
        }

        var operands = new List<ExpressionSyntax>();
        FlattenAnd(node, operands);
        for (var index = 0; index < operands.Count; index++)
        {
            var operand = operands[index];
            if (TryGetGateReceiver(operand, context.SemanticModel, dictionaryType, context.CancellationToken, out var receiver)
                && receiver is not null
                && HasFollowingLookup(operands, index, receiver, context.SemanticModel, dictionaryType, context.CancellationToken))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, operand.GetLocation()));
            }
        }
    }

    private static bool IsNestedAnd(BinaryExpressionSyntax node)
    {
        var current = node.Parent;
        while (current is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized.Parent;
        }

        return current is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalAndExpression };
    }

    private static bool TryGetGateReceiver(
        ExpressionSyntax operand,
        SemanticModel semanticModel,
        INamedTypeSymbol dictionaryType,
        CancellationToken cancellationToken,
        out ExpressionSyntax? gateReceiver)
    {
        gateReceiver = null;
        var unwrapped = ExpressionUnwrapper.Parentheses(operand);
        return TryGetIsEmptyReceiver(unwrapped, semanticModel, dictionaryType, cancellationToken, out gateReceiver)
               || TryGetCountReceiver(unwrapped, semanticModel, dictionaryType, cancellationToken, out gateReceiver);
    }

    private static bool TryGetIsEmptyReceiver(
        ExpressionSyntax unwrapped,
        SemanticModel semanticModel,
        INamedTypeSymbol dictionaryType,
        CancellationToken cancellationToken,
        out ExpressionSyntax? gateReceiver)
    {
        gateReceiver = null;
        return unwrapped is PrefixUnaryExpressionSyntax negation
               && negation.IsKind(SyntaxKind.LogicalNotExpression)
               && ExpressionUnwrapper.Parentheses(negation.Operand) is MemberAccessExpressionSyntax isEmptyAccess
               && string.Equals(isEmptyAccess.Name.Identifier.ValueText, "IsEmpty", StringComparison.Ordinal)
               && TryGetReceiverSymbol(isEmptyAccess.Expression, semanticModel, dictionaryType, cancellationToken, out gateReceiver);
    }

    private static bool TryGetCountReceiver(
        ExpressionSyntax unwrapped,
        SemanticModel semanticModel,
        INamedTypeSymbol dictionaryType,
        CancellationToken cancellationToken,
        out ExpressionSyntax? gateReceiver)
    {
        gateReceiver = null;
        if (unwrapped is not BinaryExpressionSyntax comparison)
        {
            return false;
        }

        return (IsCountForm(ExpressionUnwrapper.Parentheses(comparison.Left), comparison.Right, comparison.Kind(), semanticModel, cancellationToken, out var access)
                && TryGetReceiverSymbol(access.Expression, semanticModel, dictionaryType, cancellationToken, out gateReceiver))
               || (IsCountForm(ExpressionUnwrapper.Parentheses(comparison.Right), comparison.Left, Flip(comparison.Kind()), semanticModel, cancellationToken, out var reversedAccess)
                   && TryGetReceiverSymbol(reversedAccess.Expression, semanticModel, dictionaryType, cancellationToken, out gateReceiver));
    }

    private static bool IsCountForm(
        ExpressionSyntax countSide,
        ExpressionSyntax zeroSide,
        SyntaxKind kind,
        SemanticModel semanticModel,
        CancellationToken cancellationToken,
        [NotNullWhen(true)] out MemberAccessExpressionSyntax? access)
    {
        access = countSide as MemberAccessExpressionSyntax;
        return access is not null
               && string.Equals(access.Name.Identifier.ValueText, "Count", StringComparison.Ordinal)
               && (kind is SyntaxKind.GreaterThanExpression or SyntaxKind.NotEqualsExpression)
               && IsZero(ExpressionUnwrapper.Parentheses(zeroSide), semanticModel, cancellationToken);
    }

    private static SyntaxKind Flip(SyntaxKind kind)
    {
        if (kind is SyntaxKind.LessThanExpression)
        {
            return SyntaxKind.GreaterThanExpression;
        }

        return kind is SyntaxKind.GreaterThanExpression ? SyntaxKind.LessThanExpression : kind;
    }

    private static bool IsZero(ExpressionSyntax expression, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return semanticModel.GetConstantValue(expression, cancellationToken) is { HasValue: true, Value: 0 };
    }

    private static bool TryGetReceiverSymbol(
        ExpressionSyntax receiver,
        SemanticModel semanticModel,
        INamedTypeSymbol dictionaryType,
        CancellationToken cancellationToken,
        out ExpressionSyntax? gateReceiver)
    {
        gateReceiver = null;
        if (semanticModel.GetTypeInfo(receiver, cancellationToken).Type is not INamedTypeSymbol receiverType)
        {
            return false;
        }

        if (!SymbolEqualityComparer.Default.Equals(receiverType.OriginalDefinition, dictionaryType))
        {
            return false;
        }

        var symbol = semanticModel.GetSymbolInfo(receiver, cancellationToken).Symbol;
        if (symbol is not (ILocalSymbol or IParameterSymbol or IFieldSymbol { IsReadOnly: true }))
        {
            return false;
        }

        gateReceiver = ExpressionUnwrapper.Parentheses(receiver);
        return gateReceiver is IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax };
    }

    private static bool HasFollowingLookup(
        List<ExpressionSyntax> operands,
        int gateIndex,
        ExpressionSyntax gateReceiver,
        SemanticModel semanticModel,
        INamedTypeSymbol dictionaryType,
        CancellationToken cancellationToken)
    {
        for (var index = gateIndex + 1; index < operands.Count; index++)
        {
            var operand = ExpressionUnwrapper.Parentheses(operands[index]);
            if (operand is InvocationExpressionSyntax invocation
                && IsTryGetValueOn(invocation, gateReceiver, semanticModel, dictionaryType, cancellationToken))
            {
                return true;
            }

            if (operand is not IdentifierNameSyntax
                || semanticModel.GetSymbolInfo(operand, cancellationToken).Symbol is not (ILocalSymbol or IParameterSymbol))
            {
                return false;
            }
        }

        return false;
    }

    private static bool IsTryGetValueOn(
        InvocationExpressionSyntax invocation,
        ExpressionSyntax gateReceiver,
        SemanticModel semanticModel,
        INamedTypeSymbol dictionaryType,
        CancellationToken cancellationToken)
    {
        return semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol method
               && string.Equals(method.Name, "TryGetValue", StringComparison.Ordinal)
               && method.ReturnType.SpecialType is SpecialType.System_Boolean
               && method.ContainingType is not null
               && SymbolEqualityComparer.Default.Equals(method.ContainingType.OriginalDefinition, dictionaryType)
               && invocation.Expression is MemberAccessExpressionSyntax access
               && SyntaxFactory.AreEquivalent(ExpressionUnwrapper.Parentheses(access.Expression), gateReceiver)
               && HasSimpleKey(invocation, semanticModel, cancellationToken);
    }

    private static bool HasSimpleKey(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        return semanticModel.GetOperation(invocation, cancellationToken) is IInvocationOperation lookup
               && ArgumentLookup.At(lookup.Arguments, 0)?.Value is { } key
               && (key.ConstantValue is { HasValue: true, Value: not null }
                   || key is ILocalReferenceOperation or IParameterReferenceOperation);
    }
}
