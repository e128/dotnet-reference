using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128336: A health check implementation has no registration. Ported from
///     Meridian.Analyzer MER0012.
/// </summary>
/// <remarks>
///     A health check type that nothing registers never runs. The rule collects every source
///     IHealthCheck implementation and every AddCheck or AddTypeActivatedCheck registration
///     in the compilation, then reports an implementation with no match.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HealthCheckWithoutRegistrationAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128336";

    private const string HealthCheckInterface = "Microsoft.Extensions.Diagnostics.HealthChecks.IHealthCheck";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Health check implementation has no registration",
        "No health check registration names this implementation",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Register the check with AddCheck or AddTypeActivatedCheck, or remove the type.",
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    private static readonly ImmutableHashSet<string> RegistrationNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "AddCheck",
        "AddTypeActivatedCheck");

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
            if (start.Compilation.GetTypeByMetadataName(HealthCheckInterface) is null)
            {
                return;
            }

            var implementations = new ConcurrentDictionary<string, Location>(StringComparer.Ordinal);
            var registrations = new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);

            start.RegisterSymbolAction(
                symbolContext => CollectImplementation(symbolContext, implementations),
                SymbolKind.NamedType);
            start.RegisterSyntaxNodeAction(
                nodeContext => CollectRegistration(nodeContext, registrations),
                SyntaxKind.InvocationExpression);

            start.RegisterCompilationEndAction(endContext =>
            {
                foreach (var pair in implementations)
                {
                    if (!registrations.ContainsKey(pair.Key))
                    {
                        endContext.ReportDiagnostic(Diagnostic.Create(Rule, pair.Value));
                    }
                }
            });
        });
    }

    private static void CollectImplementation(
        SymbolAnalysisContext context,
        ConcurrentDictionary<string, Location> implementations)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (!type.AllInterfaces.Any(static @interface =>
                string.Equals(@interface.ToDisplayString(), HealthCheckInterface, StringComparison.Ordinal)))
        {
            return;
        }

        if (type.Locations.FirstOrDefault(static location => location.IsInSource) is not { } location)
        {
            return;
        }

        _ = implementations.TryAdd(type.ToDisplayString(), location);
    }

    private static void CollectRegistration(
        SyntaxNodeAnalysisContext context,
        ConcurrentDictionary<string, byte> registrations)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || !RegistrationNames.Contains(method.Name))
        {
            return;
        }

        foreach (var typeArgument in method.TypeArguments)
        {
            _ = registrations.TryAdd(typeArgument.ToDisplayString(), 0);
        }

        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            if (argument.Expression is ObjectCreationExpressionSyntax creation
                && context.SemanticModel.GetTypeInfo(creation, context.CancellationToken).Type is { } created)
            {
                _ = registrations.TryAdd(created.ToDisplayString(), 0);
            }
        }
    }
}
