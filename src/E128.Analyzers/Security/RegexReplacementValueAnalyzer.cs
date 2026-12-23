using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Security;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RegexReplacementValueAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128384";

    private const string RegexMetadataName = "System.Text.RegularExpressions.Regex";

    private const string NameSeparators = "_-$";

    private static readonly ImmutableHashSet<string> TemplateWords = ImmutableHashSet.Create(
        StringComparer.OrdinalIgnoreCase,
        "Replacement",
        "Template",
        "Substitution",
        "Format");

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Regex replacement string built from a runtime value",
        "Regex.Replace reads this runtime string as a substitution pattern, so a '$' sequence in it changes the result; escape each '$' as '$$' or pass a MatchEvaluator",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "The replacement argument of Regex.Replace is a pattern, not plain text. A runtime value that holds a " +
        "substitution sequence reaches the output altered. Escape each dollar sign or pass a MatchEvaluator.");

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
            var regex = FrameworkTypes.ResolveUnique(start.Compilation, RegexMetadataName);
            if (regex is null)
            {
                return;
            }

            start.RegisterOperationAction(operationContext => Analyze(operationContext, regex), OperationKind.Invocation);
        });
    }

    private static void Analyze(OperationAnalysisContext context, INamedTypeSymbol regex)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (!string.Equals(method.Name, "Replace", StringComparison.Ordinal)
            || !SymbolEqualityComparer.Default.Equals(method.ContainingType, regex))
        {
            return;
        }

        foreach (var argument in invocation.Arguments)
        {
            if (argument.ArgumentKind is not ArgumentKind.DefaultValue
                && argument.Parameter is { Type.SpecialType: SpecialType.System_String } parameter
                && string.Equals(parameter.Name, "replacement", StringComparison.Ordinal)
                && HasUnescapedRuntimeValue(argument.Value))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, argument.Value.Syntax.GetLocation()));
            }
        }
    }

    private static bool HasUnescapedRuntimeValue(IOperation operation)
    {
        var pending = new Stack<IOperation>();
        pending.Push(operation);
        var resolved = new HashSet<ISymbol>(SymbolEqualityComparer.Default);

        while (pending.Count > 0)
        {
            var value = OperationUnwrapper.NonUserDefinedConversions(pending.Pop());
            if (value is null || value.ConstantValue.HasValue)
            {
                continue;
            }

            var outcome = PushComposite(value, pending);
            if (outcome is PushOutcome.Unescaped)
            {
                return true;
            }

            if (outcome is PushOutcome.Pushed)
            {
                continue;
            }

            if (HandleLeaf(value, pending, resolved))
            {
                return true;
            }
        }

        return false;
    }

    private static PushOutcome PushComposite(IOperation value, Stack<IOperation> pending)
    {
        switch (value)
        {
            case IInterpolatedStringOperation interpolated:
                return PushInterpolation(interpolated, pending);

            case IBinaryOperation { OperatorKind: BinaryOperatorKind.Add } binary:
                pending.Push(binary.RightOperand);
                pending.Push(binary.LeftOperand);
                return PushOutcome.Pushed;

            case IConditionalOperation conditional:
                if (conditional.WhenFalse is not null)
                {
                    pending.Push(conditional.WhenFalse);
                }

                pending.Push(conditional.WhenTrue);
                return PushOutcome.Pushed;

            case ICoalesceOperation coalesce:
                pending.Push(coalesce.WhenNull);
                pending.Push(coalesce.Value);
                return PushOutcome.Pushed;

            case IDefaultValueOperation:
                return PushOutcome.Pushed;

            default:
                return PushOutcome.NotComposite;
        }
    }

    private static PushOutcome PushInterpolation(IInterpolatedStringOperation interpolated, Stack<IOperation> pending)
    {
        foreach (var part in interpolated.Parts)
        {
            if (part is not IInterpolationOperation interpolation || IsInertValueType(interpolation))
            {
                continue;
            }

            if (interpolation.Expression.Type is { IsValueType: true })
            {
                return PushOutcome.Unescaped;
            }

            pending.Push(interpolation.Expression);
        }

        return PushOutcome.Pushed;
    }

    private static bool HandleLeaf(IOperation value, Stack<IOperation> pending, HashSet<ISymbol> resolved)
    {
        if (value.Type is { IsValueType: true })
        {
            return false;
        }

        switch (value)
        {
            case IInvocationOperation invocation:
                return !IsDollarEscape(invocation);

            case IFieldReferenceOperation { Field: { Name: "Empty", ContainingType.SpecialType: SpecialType.System_String } }:
                return false;

            case IFieldReferenceOperation field:
                return HandleReference(field.Field, value, pending, resolved);

            case IPropertyReferenceOperation { Arguments.IsEmpty: true } property:
                return !IsTemplateName(property.Property.Name);

            case IParameterReferenceOperation parameter:
                return !IsTemplateName(parameter.Parameter.Name);

            case ILocalReferenceOperation local:
                return HandleReference(local.Local, value, pending, resolved);

            default:
                return true;
        }
    }

    private static bool HandleReference(ISymbol symbol, IOperation value, Stack<IOperation> pending, HashSet<ISymbol> resolved)
    {
        if (IsTemplateName(symbol.Name))
        {
            return false;
        }

        if (!resolved.Add(symbol) || ResolveInitializer(value) is not { } initializer)
        {
            return true;
        }

        pending.Push(initializer);
        return false;
    }

    private static IOperation? ResolveInitializer(IOperation value)
    {
        return FipsSymbolHelpers.ResolveInitializer(value);
    }

    private static bool IsInertValueType(IInterpolationOperation interpolation)
    {
        return interpolation.Expression.Type is { IsValueType: true }
            && interpolation.Syntax is InterpolationSyntax { FormatClause: null };
    }

    private enum PushOutcome
    {
        NotComposite = 0,
        Pushed = 1,
        Unescaped = 2,
    }

    private static bool IsDollarEscape(IInvocationOperation invocation)
    {
        var method = invocation.TargetMethod;
        if (method.IsStatic
            || method.ContainingType.SpecialType is not SpecialType.System_String
            || !string.Equals(method.Name, "Replace", StringComparison.Ordinal))
        {
            return false;
        }

        string? oldValue = null;
        string? newValue = null;
        foreach (var argument in invocation.Arguments)
        {
            var text = argument.Value.ConstantValue is { HasValue: true, Value: string constant } ? constant : null;
            var name = argument.Parameter?.Name;
            if (string.Equals(name, "oldValue", StringComparison.Ordinal))
            {
                oldValue = text;
            }
            else if (string.Equals(name, "newValue", StringComparison.Ordinal))
            {
                newValue = text;
            }
        }

        return string.Equals(oldValue, "$", StringComparison.Ordinal)
            && string.Equals(newValue, "$$", StringComparison.Ordinal);
    }

    private static bool IsTemplateName(string name)
    {
        var words = WordSplitter.Split(name, NameSeparators);
        return words.Count > 0 && TemplateWords.Contains(words[words.Count - 1]);
    }
}
