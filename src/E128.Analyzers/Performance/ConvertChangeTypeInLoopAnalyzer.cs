using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ConvertChangeTypeInLoopAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128404";

    private const string ConvertMetadataName = "System.Convert";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Convert.ChangeType inside a loop",
        "'Convert.ChangeType' inside a loop boxes through IConvertible on every iteration — use a typed conversion or a parse method",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "Convert.ChangeType dispatches through IConvertible and boxes the result. A typed conversion avoids the per-iteration allocation.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static startContext =>
            MetadataTypes.RegisterForType(
                startContext,
                ConvertMetadataName,
                AnalyzeInvocation,
                SyntaxKind.InvocationExpression));
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, INamedTypeSymbol convertType)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (invocation.Expression is not MemberAccessExpressionSyntax access
            || !string.Equals(access.Name.Identifier.ValueText, "ChangeType", StringComparison.Ordinal)
            || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || !method.IsStatic
            || !SymbolEqualityComparer.Default.Equals(method.ContainingType, convertType)
            || LoopContext.FindEnclosingLoopBody(invocation) is null
            || LoopContext.HasConstantBound(invocation, context.SemanticModel, context.CancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }
}
