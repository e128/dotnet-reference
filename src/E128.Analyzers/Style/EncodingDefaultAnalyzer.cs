using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Style;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EncodingDefaultAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128006";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Explicit UTF-8 Encoding",
        "Use explicit UTF-8 without a byte order mark instead of Encoding.Default",
        "E128-Style",
        DiagnosticSeverity.Warning,
        true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeNode, SyntaxKind.SimpleMemberAccessExpression);
    }

    private static void AnalyzeNode(SyntaxNodeAnalysisContext context)
    {
        var memberAccess = (MemberAccessExpressionSyntax)context.Node;

        if (!string.Equals(memberAccess.Name.Identifier.ValueText, "Default", StringComparison.Ordinal))
        {
            return;
        }

        var symbolInfo = context.SemanticModel.GetSymbolInfo(memberAccess, context.CancellationToken);
        if (symbolInfo.Symbol is not IPropertySymbol property
            || !TypeSymbols.IsNamed(property.ContainingType, "Encoding", "System.Text")
            || NameofChecks.IsInsideNameof(memberAccess, context.SemanticModel, context.CancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, memberAccess.GetLocation()));
    }
}
