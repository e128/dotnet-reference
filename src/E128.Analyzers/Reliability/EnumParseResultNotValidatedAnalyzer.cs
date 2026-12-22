using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128333: A parsed enum value is not validated. Ported from Meridian.Analyzer MER0056.
/// </summary>
/// <remarks>
///     A generic Enum.Parse or Enum.TryParse call accepts any numeric value, not only a named
///     member. The rule reports the call when no Enum.IsDefined check reads the parsed value
///     in the same member body. A flags enum accepts a bit combination, so the rule stays
///     silent for it.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EnumParseResultNotValidatedAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128333";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Parsed enum value is not validated",
        "Enum.Parse can return an undefined value",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Add an Enum.IsDefined check before the parsed value is used.");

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

        context.RegisterCompilationStartAction(static start =>
        {
            var enumType = start.Compilation.GetSpecialType(SpecialType.System_Enum);
            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, enumType),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, INamedTypeSymbol enumType)
    {
        if (TryGetParsedType(context, enumType) is null)
        {
            return;
        }

        var invocation = (InvocationExpressionSyntax)context.Node;
        if (FindParsedSymbol(invocation, context) is { } value && HasDefinedCheck(value, invocation, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    private static INamedTypeSymbol? TryGetParsedType(SyntaxNodeAnalysisContext context, INamedTypeSymbol enumType)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (!IsParseName(InvocationNames.GetName(invocation))
            || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || !SymbolEqualityComparer.Default.Equals(method.ContainingType, enumType)
            || method.TypeArguments.Length is not 1
            || method.TypeArguments[0] is not INamedTypeSymbol { TypeKind: TypeKind.Enum } parsedType
            || HasFlags(parsedType))
        {
            return null;
        }

        return parsedType;
    }

    private static ISymbol? FindParsedSymbol(
        InvocationExpressionSyntax invocation,
        SyntaxNodeAnalysisContext context)
    {
        if (invocation.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator })
        {
            return context.SemanticModel.GetDeclaredSymbol(declarator, context.CancellationToken);
        }

        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            if (argument.Expression is DeclarationExpressionSyntax { Designation: SingleVariableDesignationSyntax designation })
            {
                return context.SemanticModel.GetDeclaredSymbol(designation, context.CancellationToken);
            }
        }

        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            if (argument.Expression is IdentifierNameSyntax identifier)
            {
                return context.SemanticModel.GetSymbolInfo(identifier, context.CancellationToken).Symbol;
            }
        }

        return null;
    }

    private static bool HasDefinedCheck(
        ISymbol value,
        InvocationExpressionSyntax parseCall,
        SyntaxNodeAnalysisContext context)
    {
        var body = parseCall.Ancestors().FirstOrDefault(static ancestor =>
            ancestor is BlockSyntax or ArrowExpressionClauseSyntax);
        if (body is null)
        {
            return false;
        }

        foreach (var invocation in body.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (invocation.Expression is not MemberAccessExpressionSyntax access
                || !string.Equals(access.Name.Identifier.ValueText, "IsDefined", StringComparison.Ordinal))
            {
                continue;
            }

            if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
                || method.ContainingType.SpecialType is not SpecialType.System_Enum)
            {
                continue;
            }

            foreach (var argument in invocation.ArgumentList.Arguments)
            {
                if (SymbolEqualityComparer.Default.Equals(
                        context.SemanticModel.GetSymbolInfo(argument.Expression, context.CancellationToken).Symbol,
                        value))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsParseName(string? name)
    {
        return string.Equals(name, "Parse", StringComparison.Ordinal)
               || string.Equals(name, "TryParse", StringComparison.Ordinal);
    }

    private static bool HasFlags(INamedTypeSymbol type)
    {
        return type.GetAttributes().Any(static attribute =>
            string.Equals(
                attribute.AttributeClass?.ToDisplayString(),
                "System.FlagsAttribute",
                StringComparison.Ordinal));
    }
}
