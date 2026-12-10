using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Design;

/// <summary>
///     E128338: Configuration is read outside the composition root. Ported from
///     Meridian.Analyzer MER0007.
/// </summary>
/// <remarks>
///     A configuration read in a service hides a dependency and blocks a test override.
///     Program, Startup, and a type whose name ends with Configuration or OptionsSetup are
///     the designated composition points and stay silent.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RawConfigurationReadAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128338";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Configuration read outside the composition root",
        "Read configuration at the composition root and pass a bound options value",
        "E128-Design",
        DiagnosticSeverity.Warning,
        true,
        "A service that reads IConfiguration hides a dependency and cannot be tested with a fake.");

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
            var configurationType = start.Compilation.GetTypeByMetadataName(
                "Microsoft.Extensions.Configuration.IConfiguration");
            if (configurationType is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeExpression(nodeContext, configurationType),
                SyntaxKind.ElementAccessExpression,
                SyntaxKind.SimpleMemberAccessExpression);
        });
    }

    private static void AnalyzeExpression(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol configurationType)
    {
        var node = context.Node;
        var expression = node switch
        {
            ElementAccessExpressionSyntax element => element.Expression,
            MemberAccessExpressionSyntax member => member.Expression,
            _ => null
        };

        if (expression is null
            || context.SemanticModel.GetTypeInfo(expression, context.CancellationToken).Type is not INamedTypeSymbol receiver
            || !SymbolEqualityComparer.Default.Equals(receiver, configurationType)
            || IsCompositionRoot(node))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, node.GetLocation()));
    }

    private static bool IsCompositionRoot(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is TypeDeclarationSyntax type)
            {
                var name = type.Identifier.ValueText;
                return string.Equals(name, "Program", StringComparison.Ordinal)
                    || string.Equals(name, "Startup", StringComparison.Ordinal)
                    || name.EndsWith("Configuration", StringComparison.Ordinal)
                    || name.EndsWith("OptionsSetup", StringComparison.Ordinal);
            }
        }

        return false;
    }
}
