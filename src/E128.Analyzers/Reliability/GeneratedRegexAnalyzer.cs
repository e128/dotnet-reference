using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class GeneratedRegexAnalyzer : DiagnosticAnalyzer
{
    internal const string TimeoutDiagnosticId = "E128011";
    internal const string CompiledDiagnosticId = "E128012";
    internal const string OverlappingQuantifierDiagnosticId = "E128013";
    internal const string NestedQuantifierDiagnosticId = "E128014";
    internal const string OverlappingAlternationDiagnosticId = "E128264";
    internal const string MultilineWhitespaceDiagnosticId = "E128273";
    internal const string MatchTimeoutParameterName = "matchTimeoutMilliseconds";

    private const string CompiledOptionName = "Compiled";
    private const string NonBacktrackingOptionName = "NonBacktracking";

    private static readonly DiagnosticDescriptor TimeoutRule = new(
        TimeoutDiagnosticId,
        "[GeneratedRegex] attribute is missing 'matchTimeoutMilliseconds'",
        "[GeneratedRegex] attribute is missing 'matchTimeoutMilliseconds' — add a timeout to prevent catastrophic backtracking",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true);

    private static readonly DiagnosticDescriptor CompiledRule = new(
        CompiledDiagnosticId,
        "RegexOptions.Compiled is redundant in [GeneratedRegex]",
        "RegexOptions.Compiled is ignored by the source generator — remove it to avoid confusion",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true);

    private static readonly DiagnosticDescriptor OverlappingQuantifierRule = new(
        OverlappingQuantifierDiagnosticId,
        "[GeneratedRegex] pattern has repeated wildcards that risk polynomial backtracking",
        "[GeneratedRegex] pattern contains three or more unbounded wildcards, or '\\s*' adjacent to a wildcard — this causes polynomial backtracking",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true);

    private static readonly DiagnosticDescriptor NestedQuantifierRule = new(
        NestedQuantifierDiagnosticId,
        "[GeneratedRegex] pattern has a repeated group that can split across iterations",
        "[GeneratedRegex] pattern contains a quantified group whose boundary can move between iterations (e.g., '(.+)+', '(\\w+[-.]?)+') — this causes exponential backtracking",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true);

    private static readonly DiagnosticDescriptor OverlappingAlternationRule = new(
        OverlappingAlternationDiagnosticId,
        "[GeneratedRegex] pattern has overlapping alternatives in a repeated group",
        "[GeneratedRegex] pattern has a repeated group whose alternatives can match the same text (e.g., '(a|ab)+') — this causes exponential backtracking",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true);

    private static readonly DiagnosticDescriptor MultilineWhitespaceRule = new(
        MultilineWhitespaceDiagnosticId,
        "Multiline regex uses a whitespace escape across a line boundary",
        "'\\s' matches a newline, so a Multiline pattern can cross a line boundary. Use '[ \\t]' for horizontal whitespace.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "RegexOptions.Multiline matches '^' and '$' at a line boundary. A '\\s' escape also matches '\\r' and '\\n', so a leading '^\\s*' can start a match on the previous line and a trailing '\\s*$' can consume the next line. Use '[ \\t]' for the horizontal whitespace.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [TimeoutRule, CompiledRule, OverlappingQuantifierRule, NestedQuantifierRule, OverlappingAlternationRule, MultilineWhitespaceRule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeCompilationUnit, SyntaxKind.CompilationUnit);
        context.RegisterSyntaxNodeAction(AnalyzeRegexCreation, SyntaxKind.ObjectCreationExpression);
        context.RegisterSyntaxNodeAction(AnalyzeRegexCreation, SyntaxKind.ImplicitObjectCreationExpression);
    }

    private static void AnalyzeCompilationUnit(SyntaxNodeAnalysisContext context)
    {
        foreach (var attribute in context.Node.DescendantNodes().OfType<AttributeSyntax>())
        {
            AnalyzeAttribute(context, attribute);
        }
    }

    private static void AnalyzeAttribute(SyntaxNodeAnalysisContext context, AttributeSyntax attribute)
    {
        var name = GetAttributeName(attribute);

        if (!string.Equals(name, "GeneratedRegex", StringComparison.Ordinal)
            && !string.Equals(name, "GeneratedRegexAttribute", StringComparison.Ordinal))
        {
            return;
        }

        var symbol = context.SemanticModel.GetSymbolInfo(attribute, context.CancellationToken).Symbol;
        if (symbol is not IMethodSymbol constructor)
        {
            return;
        }

        if (!IsGeneratedRegexAttribute(constructor.ContainingType))
        {
            return;
        }

        if (!HasTimeoutArgument(attribute, constructor))
        {
            context.ReportDiagnostic(Diagnostic.Create(TimeoutRule, attribute.GetLocation()));
        }

        if (HasOption(attribute, context.SemanticModel, CompiledOptionName, context.CancellationToken))
        {
            context.ReportDiagnostic(Diagnostic.Create(CompiledRule, attribute.GetLocation()));
        }

        ReportMultilineWhitespace(context, attribute);
        ReportQuantifierRules(context, attribute);
    }

    private static void ReportMultilineWhitespace(SyntaxNodeAnalysisContext context, AttributeSyntax attribute)
    {
        if (!HasOption(attribute, context.SemanticModel, "Multiline", context.CancellationToken))
        {
            return;
        }

        if (GetPatternLiteral(attribute) is not { } pattern || !HasWhitespaceEscape(pattern))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(MultilineWhitespaceRule, attribute.GetLocation()));
    }

    private static void AnalyzeRegexCreation(SyntaxNodeAnalysisContext context)
    {
        if (context.Node is not BaseObjectCreationExpressionSyntax creation)
        {
            return;
        }

        if (creation is ObjectCreationExpressionSyntax explicitCreation
            && GetSimpleTypeName(explicitCreation.Type) is not "Regex")
        {
            return;
        }

        if (!IsRegexConstructor(context, creation)
            || !HasMultilineWhitespaceEscape(context, creation))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(MultilineWhitespaceRule, creation.GetLocation()));
    }

    private static bool HasMultilineWhitespaceEscape(
        SyntaxNodeAnalysisContext context,
        BaseObjectCreationExpressionSyntax creation)
    {
        if (creation.ArgumentList is not { Arguments: var arguments } || arguments.Count is 0)
        {
            return false;
        }

        if (arguments[0].Expression is not LiteralExpressionSyntax pattern
            || !pattern.IsKind(SyntaxKind.StringLiteralExpression))
        {
            return false;
        }

        if (FindOptionsArgument(arguments) is not { } options
            || !ExpressionContainsOption(options, context.SemanticModel, "Multiline", context.CancellationToken))
        {
            return false;
        }

        return HasWhitespaceEscape(pattern.Token.ValueText);
    }

    private static bool IsRegexConstructor(
        SyntaxNodeAnalysisContext context,
        BaseObjectCreationExpressionSyntax creation)
    {
        return context.SemanticModel.GetSymbolInfo(creation, context.CancellationToken).Symbol is IMethodSymbol constructor
               && string.Equals(constructor.ContainingType.Name, "Regex", StringComparison.Ordinal)
               && IsRegularExpressionsNamespace(constructor.ContainingType.ContainingNamespace);
    }

    private static string? GetSimpleTypeName(TypeSyntax type)
    {
        return type switch
        {
            IdentifierNameSyntax id => id.Identifier.ValueText,
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            _ => null
        };
    }

    private static ExpressionSyntax? FindOptionsArgument(SeparatedSyntaxList<ArgumentSyntax> arguments)
    {
        for (var index = 0; index < arguments.Count; index++)
        {
            if (arguments[index].NameColon is { } nameColon
                && string.Equals(nameColon.Name.Identifier.ValueText, "options", StringComparison.Ordinal))
            {
                return arguments[index].Expression;
            }
        }

        return arguments.Count > 1 ? arguments[1].Expression : null;
    }

    private static bool HasWhitespaceEscape(string pattern)
    {
        const int escapeLength = 2;
        var index = 0;
        while (index < pattern.Length - 1)
        {
            if (pattern[index] != '\\')
            {
                index++;
                continue;
            }

            if (pattern[index + 1] == 's')
            {
                return true;
            }

            index += escapeLength;
        }

        return false;
    }

    private static string? GetAttributeName(AttributeSyntax attribute)
    {
        return attribute.Name switch
        {
            IdentifierNameSyntax id => id.Identifier.ValueText,
            QualifiedNameSyntax q => q.Right.Identifier.ValueText,
            _ => null
        };
    }

    private static void ReportQuantifierRules(SyntaxNodeAnalysisContext context, AttributeSyntax attribute)
    {
        if (HasOption(attribute, context.SemanticModel, NonBacktrackingOptionName, context.CancellationToken))
        {
            return;
        }

        var patternLiteral = GetPatternLiteral(attribute);
        if (patternLiteral is null)
        {
            return;
        }

        if (GeneratedRegexHelpers.HasOverlappingQuantifiers(patternLiteral)
            || GeneratedRegexBacktrackingHelpers.HasThreeUnboundedDots(patternLiteral))
        {
            context.ReportDiagnostic(Diagnostic.Create(OverlappingQuantifierRule, attribute.GetLocation()));
        }

        if (GeneratedRegexBacktrackingHelpers.HasOverlappingAlternation(patternLiteral))
        {
            context.ReportDiagnostic(Diagnostic.Create(OverlappingAlternationRule, attribute.GetLocation()));
        }

        if (!GeneratedRegexHelpers.HasNestedQuantifier(patternLiteral)
            && !GeneratedRegexBacktrackingHelpers.HasOptionalLastAtomInRepeatedGroup(patternLiteral))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(NestedQuantifierRule, attribute.GetLocation()));
    }

    private static bool HasTimeoutArgument(AttributeSyntax attribute, IMethodSymbol constructor)
    {
        if (attribute.ArgumentList is null)
        {
            return false;
        }

        var arguments = attribute.ArgumentList.Arguments;

        foreach (var arg in arguments)
        {
            if (IsNamedTimeoutArgument(arg))
            {
                return true;
            }
        }

        var positionalCount = CountPositionalArguments(arguments);
        var parameters = constructor.Parameters;
        for (var i = 0; i < parameters.Length && i < positionalCount; i++)
        {
            if (string.Equals(parameters[i].Name, MatchTimeoutParameterName, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsNamedTimeoutArgument(AttributeArgumentSyntax arg)
    {
        return (arg.NameColon is { } nameColon
                && string.Equals(
                    nameColon.Name.Identifier.ValueText,
                    MatchTimeoutParameterName,
                    StringComparison.Ordinal))
               || (arg.NameEquals is { } nameEquals
                   && string.Equals(
                       nameEquals.Name.Identifier.ValueText,
                       MatchTimeoutParameterName,
                       StringComparison.Ordinal));
    }

    private static int CountPositionalArguments(
        SeparatedSyntaxList<AttributeArgumentSyntax> arguments)
    {
        var count = 0;
        foreach (var arg in arguments)
        {
            if (arg.NameColon is null && arg.NameEquals is null)
            {
                count++;
            }
        }

        return count;
    }

    private static bool HasOption(
        AttributeSyntax attribute,
        SemanticModel semanticModel,
        string optionName,
        CancellationToken cancellationToken)
    {
        if (attribute.ArgumentList is null)
        {
            return false;
        }

        ExpressionSyntax? optionsExpression = null;
        var positionalIndex = 0;

        foreach (var arg in attribute.ArgumentList.Arguments)
        {
            if (arg.NameColon is { } nameColon
                && string.Equals(nameColon.Name.Identifier.ValueText, "options", StringComparison.Ordinal))
            {
                optionsExpression = arg.Expression;
                break;
            }

            if (arg.NameColon is null && arg.NameEquals is null)
            {
                if (positionalIndex is 1)
                {
                    optionsExpression = arg.Expression;
                    break;
                }

                positionalIndex++;
            }
        }

        return optionsExpression is not null && ExpressionContainsOption(optionsExpression, semanticModel, optionName, cancellationToken);
    }

    private static bool ExpressionContainsOption(
        ExpressionSyntax expression,
        SemanticModel semanticModel,
        string optionName,
        CancellationToken cancellationToken)
    {
        if (expression is ParenthesizedExpressionSyntax parenthesized)
        {
            return ExpressionContainsOption(parenthesized.Expression, semanticModel, optionName, cancellationToken);
        }

        if (expression is BinaryExpressionSyntax binary
            && binary.IsKind(SyntaxKind.BitwiseOrExpression))
        {
            return ExpressionContainsOption(binary.Left, semanticModel, optionName, cancellationToken)
                   || ExpressionContainsOption(binary.Right, semanticModel, optionName, cancellationToken);
        }

        if (expression is not MemberAccessExpressionSyntax memberAccess
            || !string.Equals(memberAccess.Name.Identifier.ValueText, optionName, StringComparison.Ordinal))
        {
            return false;
        }

        var symbol = semanticModel.GetSymbolInfo(memberAccess, cancellationToken).Symbol;
        return symbol is IFieldSymbol { ContainingType: { } containingType }
               && string.Equals(containingType.Name, "RegexOptions", StringComparison.Ordinal)
               && IsRegularExpressionsNamespace(containingType.ContainingNamespace);
    }

    private static bool IsGeneratedRegexAttribute(INamedTypeSymbol type)
    {
        if (!string.Equals(type.Name, "GeneratedRegexAttribute", StringComparison.Ordinal))
        {
            return false;
        }

        return IsRegularExpressionsNamespace(type.ContainingNamespace);
    }

    private static bool IsRegularExpressionsNamespace(INamespaceSymbol? ns)
    {
        var text = ns?.ContainingNamespace;
        var system = text?.ContainingNamespace;
        return ns is not null
               && text is not null
               && system is not null
               && string.Equals(ns.Name, "RegularExpressions", StringComparison.Ordinal)
               && string.Equals(text.Name, "Text", StringComparison.Ordinal)
               && string.Equals(system.Name, "System", StringComparison.Ordinal)
               && system.ContainingNamespace?.IsGlobalNamespace is true;
    }

    private static string? GetPatternLiteral(AttributeSyntax attribute)
    {
        if (attribute.ArgumentList is null)
        {
            return null;
        }

        var arguments = attribute.ArgumentList.Arguments;
        if (!arguments.Any())
        {
            return null;
        }

        var firstArg = arguments[0];
        return firstArg.NameColon is not null || firstArg.NameEquals is not null
            ? null
            : firstArg.Expression switch
            {
                LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression) =>
                    literal.Token.ValueText,
                _ => null
            };
    }
}
