using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     E128294: Flags a gRPC service that enables detailed error responses.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class GrpcDetailedErrorsAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128294";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "gRPC detailed errors are enabled",
        "Detailed error responses send exception text to clients",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "GrpcServiceOptions.EnableDetailedErrors sends exception text to every client. " +
        "Development needs it, and a production service leaks internal detail.");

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
            var serviceOptions = start.Compilation.GetTypeByMetadataName(
                "Grpc.AspNetCore.Server.GrpcServiceOptions");
            if (serviceOptions is null)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeAssignment(nodeContext, serviceOptions),
                SyntaxKind.SimpleAssignmentExpression);
        });
    }

    private static void AnalyzeAssignment(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol serviceOptions)
    {
        var assignment = (AssignmentExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(assignment.Left, context.CancellationToken).Symbol
                is not IPropertySymbol { Name: "EnableDetailedErrors" } property
            || !TypeSymbols.Matches(property.ContainingType, serviceOptions)
            || context.SemanticModel.GetConstantValue(assignment.Right, context.CancellationToken)
                is not { HasValue: true, Value: true })
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, assignment.GetLocation()));
    }
}
