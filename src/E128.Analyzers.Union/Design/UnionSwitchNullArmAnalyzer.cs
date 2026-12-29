using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Design;

/// <summary>
///     E128436: Reports an exhaustive switch expression over a union or a closed hierarchy that
///     has no null arm and no catch-all arm. A default union has a null Value, so the switch
///     expression throws SwitchExpressionException at runtime with no compiler warning. CS8509
///     covers only a missing case type, and E128220 owns a discard or var arm.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnionSwitchNullArmAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = UnionRuleIds.UnionSwitchNullArm;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Union or closed-hierarchy switch expression has no null arm",
        "Switch expression over '{0}' has no arm that handles null. A null input throws at runtime.",
        "E128-Design",
        DiagnosticSeverity.Warning,
        true);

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

        context.RegisterSyntaxNodeAction(AnalyzeSwitchExpression, SyntaxKind.SwitchExpression);
    }

    private static void AnalyzeSwitchExpression(SyntaxNodeAnalysisContext context)
    {
        var switchExpression = (SwitchExpressionSyntax)context.Node;
        if (UnionSwitchStatementMissingCaseAnalyzer.GetGoverningType(
                context.SemanticModel,
                switchExpression.GoverningExpression,
                context.CancellationToken) is not { } governingType)
        {
            return;
        }

        if (switchExpression.Arms.Any(static arm => arm.WhenClause is null && IsNullOrCatchAll(arm.Pattern)))
        {
            return;
        }

        var caseTypes = UnionSwitchStatementMissingCaseAnalyzer.GetCaseTypes(governingType, context.Compilation);
        if (caseTypes.IsEmpty
            || !SwitchCaseCoverage.TryFindMissing(
                switchExpression,
                caseTypes,
                context.SemanticModel,
                context.CancellationToken,
                out var missing)
            || !missing.IsEmpty)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            switchExpression.SwitchKeyword.GetLocation(),
            governingType.Name));
    }

    private static bool IsNullOrCatchAll(PatternSyntax pattern)
    {
        return pattern.DescendantNodesAndSelf(static node => node is ParenthesizedPatternSyntax
                or BinaryPatternSyntax { RawKind: (int)SyntaxKind.OrPattern })
            .Any(static node => node is DiscardPatternSyntax or VarPatternSyntax
                || node is ConstantPatternSyntax constant
                && ExpressionUnwrapper.Parentheses(constant.Expression).IsKind(SyntaxKind.NullLiteralExpression));
    }
}
