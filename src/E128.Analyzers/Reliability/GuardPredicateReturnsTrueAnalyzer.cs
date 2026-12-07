using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128292: Flags a guard predicate that returns true from a catch block, so a failed
///     check grants access.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class GuardPredicateReturnsTrueAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128292";

    private static readonly string[] GuardPrefixes =
    [
        "Is",
        "Has",
        "Can",
        "Should",
        "Allow",
        "Permit",
        "Authorize",
        "Validate",
        "Check",
        "Verify",
        "Supports",
        "Contains",
        "Exists",
        "Ensure"
    ];

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Guard predicate returns true from a catch block",
        "The guard returns true when the check throws, so a failure grants access",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A predicate named as a guard reports whether a check passed. Returning true from a catch block " +
        "treats an exception in the check as a pass.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeCatchClause, SyntaxKind.CatchClause);
    }

    private static void AnalyzeCatchClause(SyntaxNodeAnalysisContext context)
    {
        var catchClause = (CatchClauseSyntax)context.Node;
        if (catchClause.Block.Statements.LastOrDefault()
                is not ReturnStatementSyntax { Expression: LiteralExpressionSyntax literal }
            || !literal.IsKind(SyntaxKind.TrueLiteralExpression)
            || !TryGetGuardName(context, catchClause, out _))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, literal.GetLocation()));
    }

    private static bool TryGetGuardName(
        SyntaxNodeAnalysisContext context,
        CatchClauseSyntax catchClause,
        out string name)
    {
        foreach (var ancestor in catchClause.Ancestors())
        {
            switch (ancestor)
            {
                case MethodDeclarationSyntax method:
                    name = method.Identifier.ValueText;
                    return IsBooleanGuard(context.SemanticModel.GetDeclaredSymbol(
                        method,
                        context.CancellationToken));

                case LocalFunctionStatementSyntax localFunction:
                    name = localFunction.Identifier.ValueText;
                    return IsBooleanGuard(context.SemanticModel.GetDeclaredSymbol(
                        localFunction,
                        context.CancellationToken));

                case AccessorDeclarationSyntax { Parent.Parent: PropertyDeclarationSyntax property }:
                    name = property.Identifier.ValueText;
                    return IsBooleanGuard(context.SemanticModel.GetDeclaredSymbol(
                        property,
                        context.CancellationToken));

                case AnonymousFunctionExpressionSyntax:
                    name = string.Empty;
                    return false;

                default:
                    continue;
            }
        }

        name = string.Empty;
        return false;
    }

    private static bool IsBooleanGuard(ISymbol? symbol)
    {
        if (symbol is null)
        {
            return false;
        }

        var returnsBoolean = symbol switch
        {
            IMethodSymbol method => method.ReturnType.SpecialType is SpecialType.System_Boolean,
            IPropertySymbol property => property.Type.SpecialType is SpecialType.System_Boolean,
            _ => false
        };

        return returnsBoolean && HasGuardPrefix(symbol.Name);
    }

    private static bool HasGuardPrefix(string name)
    {
        foreach (var prefix in GuardPrefixes)
        {
            if (name.Length > prefix.Length
                && name.StartsWith(prefix, StringComparison.Ordinal)
                && char.IsUpper(name[prefix.Length]))
            {
                return true;
            }
        }

        return false;
    }
}
