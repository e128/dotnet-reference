using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128340: A private params array parameter is only read. Ported from
///     ZeroAlloc.Analyzers ZA0110.
/// </summary>
/// <remarks>
///     A params array allocates on every call that passes individual arguments. A
///     params ReadOnlySpan parameter takes the arguments from the stack. The rule reads a
///     private method only, so the rewrite cannot break a public contract. An async method
///     cannot declare a span parameter, so the rule skips one.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ParamsArrayReadOnlyAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128340";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Params array parameter is only read",
        "Declare the parameter as params ReadOnlySpan instead",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "A params ReadOnlySpan parameter takes the arguments from the stack on .NET 8 and later.");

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
        context.RegisterSyntaxNodeAction(AnalyzeMethod, SyntaxKind.MethodDeclaration);
    }

    private static void AnalyzeMethod(SyntaxNodeAnalysisContext context)
    {
        var method = (MethodDeclarationSyntax)context.Node;
        if (!method.Modifiers.Any(SyntaxKind.PrivateKeyword)
            || method.Modifiers.Any(SyntaxKind.AsyncKeyword)
            || context.SemanticModel.GetDeclaredSymbol(method, context.CancellationToken) is not IMethodSymbol symbol
            || symbol.MethodKind is not MethodKind.Ordinary
            || method.Body is null)
        {
            return;
        }

        foreach (var parameter in method.ParameterList.Parameters)
        {
            ReportIfReadOnly(context, parameter, method.Body);
        }
    }

    private static void ReportIfReadOnly(
        SyntaxNodeAnalysisContext context,
        ParameterSyntax parameter,
        BlockSyntax body)
    {
        if (!parameter.Modifiers.Any(SyntaxKind.ParamsKeyword)
            || parameter.Type is not ArrayTypeSyntax
            || parameter.Identifier.ValueText is not { Length: > 0 } name
            || !IsReadOnlyUse(name, body))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, parameter.GetLocation()));
    }

    private static bool IsReadOnlyUse(string name, BlockSyntax body)
    {
        foreach (var identifier in body.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (!string.Equals(identifier.Identifier.ValueText, name, StringComparison.Ordinal))
            {
                continue;
            }

            if (IsWriteOrEscape(identifier))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsWriteOrEscape(IdentifierNameSyntax identifier)
    {
        if (identifier.Parent is AssignmentExpressionSyntax assignment && assignment.Left == identifier)
        {
            return true;
        }

        if (identifier.Parent is ElementAccessExpressionSyntax element
            && element.Parent is AssignmentExpressionSyntax elementAssignment
            && elementAssignment.Left == element)
        {
            return true;
        }

        if (identifier.Parent is ReturnStatementSyntax or ArgumentSyntax or LambdaExpressionSyntax)
        {
            return true;
        }

        return false;
    }
}
