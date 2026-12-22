using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128258: A service-collection lookup throws <see cref="InvalidOperationException"/> from
///     <c lang="csharp">Enumerable.First</c> or <c lang="csharp">Single</c> and names no key.
///     Use <c lang="csharp">FirstOrDefault</c> and throw an exception that names the extension.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ServiceLookupWithoutKeyAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128258";

    private const string EnumerableMetadataName = "System.Linq.Enumerable";

    private const string ServiceProviderExtensionsMetadataName =
        "Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions";

    private const string GetServicesName = "GetServices";

    private const string GetKeyedServicesName = "GetKeyedServices";

    private const string KeyedServiceProviderExtensionsMetadataName =
        "Microsoft.Extensions.DependencyInjection.ServiceProviderKeyedServiceExtensions";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Service lookup throws a generic exception with no key",
        "'{0}' throws when no service matches and names no key: use '{1}' and throw an exception that names the key",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "Enumerable.First and Enumerable.Single throw an InvalidOperationException that names no key. Use FirstOrDefault or SingleOrDefault, then throw an exception that names the missing service or extension.");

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
            if (!SyntaxTokenScan.ContainsAny(
                    start.Compilation,
                    ["GetServices", "GetKeyedServices"],
                    start.CancellationToken))
            {
                return;
            }

            var enumerable = start.Compilation.GetTypeByMetadataName(EnumerableMetadataName);
            var serviceProviderExtensions = start.Compilation.GetTypeByMetadataName(ServiceProviderExtensionsMetadataName);
            var keyedExtensions = start.Compilation.GetTypeByMetadataName(KeyedServiceProviderExtensionsMetadataName);

            if (enumerable is null || (serviceProviderExtensions is null && keyedExtensions is null))
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                node => Analyze(node, enumerable, serviceProviderExtensions, keyedExtensions),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void Analyze(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol enumerable,
        INamedTypeSymbol? serviceProviderExtensions,
        INamedTypeSymbol? keyedExtensions)
    {
        if (context.Node is not InvocationExpressionSyntax syntax
            || context.SemanticModel.GetSymbolInfo(syntax, context.CancellationToken).Symbol is not IMethodSymbol method
            || !SymbolEqualityComparer.Default.Equals(method.ContainingType, enumerable)
            || !TryGetReplacement(method.Name, out var replacement)
            || GetSource(syntax, method) is not { } source
            || !IsGetServicesCall(source, context, enumerable, serviceProviderExtensions, keyedExtensions))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            syntax.GetLocation(),
            method.Name,
            replacement));
    }

    private static bool TryGetReplacement(string name, out string replacement)
    {
        switch (name)
        {
            case "First":
                replacement = "FirstOrDefault";
                return true;
            case "Single":
                replacement = "SingleOrDefault";
                return true;
            default:
                replacement = string.Empty;
                return false;
        }
    }

    private static ExpressionSyntax? GetSource(InvocationExpressionSyntax syntax, IMethodSymbol method)
    {
        return method.ReducedFrom is not null && syntax.Expression is MemberAccessExpressionSyntax access
            ? access.Expression
            : syntax.ArgumentList.Arguments.Count > 0
                ? syntax.ArgumentList.Arguments[0].Expression
                : null;
    }

    private static bool IsLookup(IMethodSymbol method, string name, INamedTypeSymbol? extensions)
    {
        return extensions is not null
               && string.Equals(method.Name, name, StringComparison.Ordinal)
               && SymbolEqualityComparer.Default.Equals(method.ContainingType, extensions);
    }

    private static bool IsGetServicesCall(
        ExpressionSyntax expression,
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol enumerable,
        INamedTypeSymbol? serviceProviderExtensions,
        INamedTypeSymbol? keyedExtensions)
    {
        var current = ExpressionUnwrapper.Parentheses(expression);

        while (current is InvocationExpressionSyntax invocation
               && context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is IMethodSymbol method)
        {
            if (IsLookup(method, GetServicesName, serviceProviderExtensions)
                || IsLookup(method, GetKeyedServicesName, keyedExtensions))
            {
                return true;
            }

            if (!string.Equals(method.Name, "Where", StringComparison.Ordinal)
                || !SymbolEqualityComparer.Default.Equals(method.ContainingType, enumerable)
                || GetSource(invocation, method) is not { } source)
            {
                return false;
            }

            current = ExpressionUnwrapper.Parentheses(source);
        }

        return false;
    }

}
