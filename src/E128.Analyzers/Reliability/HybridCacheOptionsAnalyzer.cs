using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128420: Reports a <c lang="csharp">HybridCache.GetOrCreateAsync</c> call with no
///     <c lang="csharp">HybridCacheEntryOptions</c> argument. The entry then follows the cache
///     default expiration policy instead of an explicit per entry policy.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HybridCacheOptionsAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128420";

    internal const string HybridCacheMetadataName = "Microsoft.Extensions.Caching.Hybrid.HybridCache";

    internal const string EntryOptionsMetadataName = "Microsoft.Extensions.Caching.Hybrid.HybridCacheEntryOptions";

    private const string GetOrCreateName = "GetOrCreateAsync";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "HybridCache entry created without explicit options",
        "This GetOrCreateAsync call passes no HybridCacheEntryOptions. The entry uses the cache default expiration.",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A HybridCache entry without HybridCacheEntryOptions follows the configured default " +
        "expiration. Set LocalCacheExpiration or Expiration per entry when the entry needs " +
        "its own lifetime.");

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
            var types = MetadataTypes.Find(start.Compilation, HybridCacheMetadataName);
            if (types.IsEmpty)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, types),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeInvocation(
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> types)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (!IsReportedShape(invocation, context.SemanticModel, types, context.CancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation()));
    }

    private static bool IsReportedShape(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        ImmutableArray<INamedTypeSymbol> types,
        System.Threading.CancellationToken cancellationToken)
    {
        return invocation.Expression is MemberAccessExpressionSyntax memberAccess
               && string.Equals(memberAccess.Name.Identifier.ValueText, GetOrCreateName, StringComparison.Ordinal)
               && semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol method
               && MetadataTypes.Contains(types, method.ContainingType)
               && !BindsEntryOptions(invocation, method, semanticModel.Compilation);
    }

    private static bool BindsEntryOptions(
        InvocationExpressionSyntax invocation,
        IMethodSymbol method,
        Compilation compilation)
    {
        var positional = 0;
        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            var parameter = GetParameter(argument, method, positional);
            if (argument.NameColon is null)
            {
                positional++;
            }

            if (parameter is not null && IsEntryOptionsParameter(parameter, compilation))
            {
                return true;
            }
        }

        return false;
    }

    private static IParameterSymbol? GetParameter(ArgumentSyntax argument, IMethodSymbol method, int positional)
    {
        if (argument.NameColon is not null)
        {
            return method.Parameters.FirstOrDefault(parameter =>
                string.Equals(parameter.Name, argument.NameColon.Name.Identifier.ValueText, StringComparison.Ordinal));
        }

        return positional < method.Parameters.Length ? method.Parameters[positional] : null;
    }

    private static bool IsEntryOptionsParameter(IParameterSymbol parameter, Compilation compilation)
    {
        return MetadataTypes.Contains(
                   MetadataTypes.Find(compilation, EntryOptionsMetadataName),
                   parameter.Type)
               || string.Equals(parameter.Name, "options", StringComparison.Ordinal);
    }
}
