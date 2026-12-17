using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class GenericSwitchBoxingAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128400";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Generic switch boxes nullable and enum values",
        "Switching on generic '{0}' with a type pattern boxes nullable and enum values; test the type before the switch",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "A switch over an unconstrained type parameter must box the value to test a concrete type pattern. " +
        "A nullable or enum value then pays a box on every switch.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeSwitchExpression, SyntaxKind.SwitchExpression);
        context.RegisterSyntaxNodeAction(AnalyzeSwitchStatement, SyntaxKind.SwitchStatement);
    }

    private static void AnalyzeSwitchExpression(SyntaxNodeAnalysisContext context)
    {
        var switchExpression = (SwitchExpressionSyntax)context.Node;
        if (GetBoxingTypeParameter(switchExpression.GoverningExpression, context) is not { } typeParameter)
        {
            return;
        }

        foreach (var arm in switchExpression.Arms)
        {
            if (IsBoxingPattern(arm.Pattern, context.SemanticModel, context.CancellationToken))
            {
                Report(context, switchExpression.GetLocation(), typeParameter);
                return;
            }
        }
    }

    private static void AnalyzeSwitchStatement(SyntaxNodeAnalysisContext context)
    {
        var switchStatement = (SwitchStatementSyntax)context.Node;
        if (GetBoxingTypeParameter(switchStatement.Expression, context) is not { } typeParameter)
        {
            return;
        }

        foreach (var label in switchStatement.Sections.SelectMany(static section => section.Labels))
        {
            if (label is CasePatternSwitchLabelSyntax patternLabel
                && IsBoxingPattern(patternLabel.Pattern, context.SemanticModel, context.CancellationToken))
            {
                Report(context, switchStatement.GetLocation(), typeParameter);
                return;
            }
        }
    }

    private static ITypeParameterSymbol? GetBoxingTypeParameter(
        ExpressionSyntax expression,
        SyntaxNodeAnalysisContext context)
    {
        return context.SemanticModel.GetTypeInfo(expression, context.CancellationToken).Type is ITypeParameterSymbol parameter
               && !parameter.IsReferenceType
            ? parameter
            : null;
    }

    private static void Report(SyntaxNodeAnalysisContext context, Location location, ITypeParameterSymbol typeParameter)
    {
        context.ReportDiagnostic(Diagnostic.Create(Rule, location, typeParameter.Name));
    }

    private static bool IsBoxingPattern(PatternSyntax pattern, SemanticModel model, CancellationToken cancellationToken)
    {
        var pending = new Stack<PatternSyntax>();
        pending.Push(pattern);
        while (pending.Count > 0)
        {
            if (IsBoxingPatternNode(pending.Pop(), model, pending, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsBoxingPatternNode(
        PatternSyntax pattern,
        SemanticModel model,
        Stack<PatternSyntax> pending,
        CancellationToken cancellationToken)
    {
        return pattern switch
        {
            TypePatternSyntax typePattern => IsBoxingType(model.GetTypeInfo(typePattern.Type, cancellationToken).Type),
            DeclarationPatternSyntax declarationPattern => IsBoxingType(model.GetTypeInfo(declarationPattern.Type, cancellationToken).Type),
            RecursivePatternSyntax recursivePattern => recursivePattern.Type is not null
                && IsBoxingType(model.GetTypeInfo(recursivePattern.Type, cancellationToken).Type),
            ParenthesizedPatternSyntax parenthesizedPattern => Push(pending, parenthesizedPattern.Pattern),
            BinaryPatternSyntax binaryPattern => PushBinary(pending, binaryPattern),
            _ => false
        };
    }

    private static bool Push(Stack<PatternSyntax> pending, PatternSyntax pattern)
    {
        pending.Push(pattern);
        return false;
    }

    private static bool PushBinary(Stack<PatternSyntax> pending, BinaryPatternSyntax binaryPattern)
    {
        pending.Push(binaryPattern.Left);
        pending.Push(binaryPattern.Right);
        return false;
    }

    private static bool IsBoxingType(ITypeSymbol? type)
    {
        return type is not null
               && type.TypeKind is not TypeKind.TypeParameter
               && type.SpecialType is not SpecialType.System_Object;
    }
}
