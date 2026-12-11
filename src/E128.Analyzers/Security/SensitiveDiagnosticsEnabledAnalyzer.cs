using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Security;

/// <summary>
///     E128348: Reports diagnostics switches that write sensitive data to logs. Covers EF Core
///     <c lang="csharp">EnableSensitiveDataLogging</c> and the
///     <c lang="csharp">IdentityModelEventSource</c> switches <c lang="csharp">ShowPII</c> and
///     <c lang="csharp">LogCompleteSecurityArtifact</c> outside a development guard.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SensitiveDiagnosticsEnabledAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128348";

    private const string OptionsBuilderMetadataName = "Microsoft.EntityFrameworkCore.DbContextOptionsBuilder";

    private const string EventSourceMetadataName = "Microsoft.IdentityModel.Logging.IdentityModelEventSource";

    private const string DataLoggingEffect = "writes parameter values and entity data to logs and exception messages";

    private const string ShowPiiEffect = "writes personal data from tokens and requests to logs";

    private const string ArtifactEffect =
        "writes complete security tokens to logs, where anyone who reads the logs can replay them";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Sensitive diagnostics enabled outside development",
        "'{0}' {1}",
        "E128-Security",
        DiagnosticSeverity.Warning,
        true,
        "Sensitive logging writes credentials, personal data or complete tokens to logs. Enable " +
        "it only inside a development guard.");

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
        {
            var optionsBuilder = startContext.Compilation.GetTypeByMetadataName(OptionsBuilderMetadataName);
            var eventSource = startContext.Compilation.GetTypeByMetadataName(EventSourceMetadataName);
            if (optionsBuilder is null && eventSource is null)
            {
                return;
            }

            startContext.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, optionsBuilder),
                SyntaxKind.InvocationExpression);
            startContext.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeAssignment(nodeContext, eventSource),
                SyntaxKind.SimpleAssignmentExpression);
        });
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, INamedTypeSymbol? optionsBuilder)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        if (optionsBuilder is null
            || invocation.Expression is not MemberAccessExpressionSyntax access
            || !string.Equals(
                access.Name.Identifier.ValueText,
                "EnableSensitiveDataLogging",
                StringComparison.Ordinal)
            || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
                is not IMethodSymbol method
            || !SymbolEqualityComparer.Default.Equals(method.ContainingType, optionsBuilder)
            || !EnablesIt(invocation, context)
            || IsInDevelopmentGuard(invocation, context))
        {
            return;
        }

        Report(context, invocation, "EnableSensitiveDataLogging", DataLoggingEffect);
    }

    private static void AnalyzeAssignment(SyntaxNodeAnalysisContext context, INamedTypeSymbol? eventSource)
    {
        var assignment = (AssignmentExpressionSyntax)context.Node;

        if (eventSource is null
            || assignment.Left is not MemberAccessExpressionSyntax access
            || context.SemanticModel.GetSymbolInfo(access, context.CancellationToken).Symbol
                is not IPropertySymbol property
            || !SymbolEqualityComparer.Default.Equals(property.ContainingType, eventSource)
            || context.SemanticModel.GetConstantValue(assignment.Right, context.CancellationToken)
                is not { HasValue: true, Value: true }
            || IsInDevelopmentGuard(assignment, context)
            || Effect(property.Name) is not { } effect)
        {
            return;
        }

        Report(context, assignment, "IdentityModelEventSource." + property.Name, effect);
    }

    private static string? Effect(string propertyName)
    {
        if (string.Equals(propertyName, "ShowPII", StringComparison.Ordinal))
        {
            return ShowPiiEffect;
        }

        return string.Equals(propertyName, "LogCompleteSecurityArtifact", StringComparison.Ordinal)
            ? ArtifactEffect
            : null;
    }

    private static bool EnablesIt(InvocationExpressionSyntax invocation, SyntaxNodeAnalysisContext context)
    {
        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            if (context.SemanticModel.GetTypeInfo(argument.Expression, context.CancellationToken).Type
                    is not { SpecialType: SpecialType.System_Boolean })
            {
                continue;
            }

            return context.SemanticModel.GetConstantValue(argument.Expression, context.CancellationToken)
                is { HasValue: true, Value: true };
        }

        return true;
    }

    private static bool IsInDevelopmentGuard(SyntaxNode node, SyntaxNodeAnalysisContext context)
    {
        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is IfStatementSyntax ifStatement
                && ifStatement.Statement.Span.Contains(node.Span)
                && IsDevelopmentCondition(ifStatement.Condition, context))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsDevelopmentCondition(ExpressionSyntax condition, SyntaxNodeAnalysisContext context)
    {
        foreach (var invocation in condition.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
        {
            if (invocation.Expression is not MemberAccessExpressionSyntax guard)
            {
                continue;
            }

            if (string.Equals(guard.Name.Identifier.ValueText, "IsDevelopment", StringComparison.Ordinal))
            {
                return true;
            }

            if (string.Equals(guard.Name.Identifier.ValueText, "IsEnvironment", StringComparison.Ordinal)
                && invocation.ArgumentList.Arguments.Count is 1
                && context.SemanticModel.GetConstantValue(
                        invocation.ArgumentList.Arguments[0].Expression,
                        context.CancellationToken) is { HasValue: true } development
                && string.Equals(development.Value as string, "Development", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static void Report(
        SyntaxNodeAnalysisContext context,
        SyntaxNode node,
        string setting,
        string effect)
    {
        context.ReportDiagnostic(Diagnostic.Create(Rule, node.GetLocation(), setting, effect));
    }
}
