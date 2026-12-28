using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Design;

/// <summary>
///     E128435: Reports a switch statement over a union or a closed hierarchy that has no arm for
///     a case type and no default section that throws. CS8509 checks only switch expressions, so
///     the unhandled case type falls through silently. A switch that ends in a null, discard, or
///     var label stays silent, because E128220 owns that shape.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnionSwitchStatementMissingCaseAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = UnionRuleIds.SwitchStatementMissingCase;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Union or closed-hierarchy switch statement omits a case type",
        "Switch over '{0}' does not handle case '{1}' and has no throwing default. The case falls through silently.",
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

        context.RegisterSyntaxNodeAction(AnalyzeSwitchStatement, SyntaxKind.SwitchStatement);
    }

    private static void AnalyzeSwitchStatement(SyntaxNodeAnalysisContext context)
    {
        var switchStatement = (SwitchStatementSyntax)context.Node;
        if (switchStatement.Expression is null
            || GetGoverningType(context.SemanticModel, switchStatement.Expression, context.CancellationToken)
                is not { } governingType
            || EndsInSkippedPattern(switchStatement)
            || HasThrowingDefault(switchStatement))
        {
            return;
        }

        var caseTypes = GetCaseTypes(governingType, context.Compilation);
        if (caseTypes.IsEmpty
            || !SwitchCaseCoverage.TryFindMissing(
                switchStatement,
                caseTypes,
                context.SemanticModel,
                context.CancellationToken,
                out var missing)
            || missing.IsEmpty)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            switchStatement.SwitchKeyword.GetLocation(),
            governingType.Name,
            missing[0].Name));
    }

    internal static INamedTypeSymbol? GetGoverningType(
        SemanticModel model,
        ExpressionSyntax expression,
        System.Threading.CancellationToken cancellationToken)
    {
        var type = model.GetTypeInfo(expression, cancellationToken).Type;
        if (type is null)
        {
            return null;
        }

        var unwrapped = TypeSymbols.UnwrapNullable(type);
        if (unwrapped is not INamedTypeSymbol named)
        {
            return null;
        }

        return UnionTypes.IsUnion(named) || ClosedHierarchy.IsClosed(named) ? named : null;
    }

    internal static ImmutableArray<ITypeSymbol> GetCaseTypes(INamedTypeSymbol type, Compilation compilation)
    {
        if (UnionTypes.IsUnion(type) && type.IsUnion)
        {
            return type.UnionCaseTypes;
        }

        return ClosedHierarchy.IsClosed(type) ? ClosedHierarchy.CaseTypes(type, compilation) : [];
    }

    private static bool EndsInSkippedPattern(SwitchStatementSyntax switchStatement)
    {
        if (switchStatement.Sections.Count is 0)
        {
            return false;
        }

        var section = switchStatement.Sections.Last();
        if (section.Labels.Count is 0)
        {
            return false;
        }

        return section.Labels.Last() switch
        {
            CasePatternSwitchLabelSyntax label => IsSkippedPattern(label.Pattern),
            CaseSwitchLabelSyntax
            {
                Value: LiteralExpressionSyntax { RawKind: (int)SyntaxKind.NullLiteralExpression }
            } => true,
            _ => false
        };
    }

    private static bool IsSkippedPattern(PatternSyntax pattern)
    {
        return pattern switch
        {
            DiscardPatternSyntax or VarPatternSyntax => true,
            ConstantPatternSyntax
            {
                Expression: LiteralExpressionSyntax { RawKind: (int)SyntaxKind.NullLiteralExpression }
            } => true,
            _ => false
        };
    }

    private static bool HasThrowingDefault(SwitchStatementSyntax switchStatement)
    {
        foreach (var section in switchStatement.Sections)
        {
            foreach (var label in section.Labels)
            {
                if (label is DefaultSwitchLabelSyntax && EndsWithThrow(section))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool EndsWithThrow(SwitchSectionSyntax section)
    {
        if (section.Statements.Count is 0)
        {
            return false;
        }

        return section.Statements.Last() switch
        {
            ThrowStatementSyntax => true,
            BlockSyntax { Statements.Count: > 0 } block => block.Statements.Last() is ThrowStatementSyntax,
            _ => false
        };
    }
}
