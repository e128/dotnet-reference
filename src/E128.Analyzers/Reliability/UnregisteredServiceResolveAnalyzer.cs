using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128103: Reports a service type resolved through <c lang="csharp">GetRequiredService&lt;T&gt;()</c>
///     or a constructor parameter of a DI-registered type when no <c lang="csharp">Add*</c> or
///     <c lang="csharp">TryAdd*</c> registration for that type exists in the same compilation. The container
///     throws <c lang="csharp">InvalidOperationException</c> at runtime for such a resolve. Also reports a
///     named <c lang="csharp">HttpClient</c> resolved through <c lang="csharp">CreateClient("name")</c> when no
///     <c lang="csharp">AddHttpClient("name", ...)</c> call registers that name.
/// </summary>
/// <remarks>
///     The option <c lang="csharp">e128_registered_services</c> holds comma-separated entries. A simple type name
///     counts as a registered service. An <c lang="csharp">HttpClient:name</c> entry counts as a registered named
///     client. A name in the option counts as registered, so a registration that lives in another assembly does not
///     report. Framework types that only a non-generic extension registers, such as
///     <c lang="csharp">HttpClient</c> and <c lang="csharp">HybridCache</c>, need no option entry. A named client
///     registration is matched on the <c lang="csharp">AddHttpClient</c> extension type, so an unrelated method
///     with the same name never counts. The empty name and the unnamed overload count as the default client.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnregisteredServiceResolveAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128103";

    private const string RegisteredServicesOptionKey = "e128_registered_services";

    private const string HttpClientOptionPrefix = "HttpClient:";

    private const string HttpClientFactoryTypeName = "System.Net.Http.IHttpClientFactory";

    private const string HttpClientExtensionsTypeName =
        "Microsoft.Extensions.DependencyInjection.HttpClientFactoryServiceCollectionExtensions";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "DI resolve without a registration in the compilation",
        "'{0}' is resolved but has no DI registration in this compilation",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A service type resolved through GetRequiredService<T>() or a constructor parameter of a " +
        "DI-registered type must have an Add* or TryAdd* registration in the same compilation. Without " +
        "one the DI container throws InvalidOperationException at runtime.",
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    private static readonly DiagnosticDescriptor ClientNameRule = new(
        DiagnosticId,
        "Named HttpClient resolve without a registration in the compilation",
        "'{0}' is resolved as a named HttpClient but has no AddHttpClient registration in this compilation",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A named HttpClient resolved through IHttpClientFactory.CreateClient(name) must have a matching " +
        "AddHttpClient(name, ...) registration in the same compilation. Without one the client carries no " +
        "registered configuration and the name is likely a typo.",
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    private static readonly ImmutableHashSet<string> ResolveMethodNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "GetRequiredService");

    private static readonly ImmutableHashSet<string> FrameworkProvidedServices = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "ILogger",
        "ILoggerFactory",
        "IOptions",
        "IOptionsSnapshot",
        "IOptionsMonitor",
        "IHttpClientFactory",
        "HttpClient",
        "HybridCache",
        "IServer",
        "TracerProvider",
        "IChatCompletionService",
        "ITextEmbeddingService",
        "IImageEmbeddingService",
        "IServiceProvider",
        "IConfiguration",
        "IHostEnvironment",
        "IEnumerable");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule, ClientNameRule];

    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(OnCompilationStart);
    }

    private static void OnCompilationStart(CompilationStartAnalysisContext context)
    {
        var (configuredServices, configuredClientNames) =
            ReadConfiguredRegistrations(context.Options.AnalyzerConfigOptionsProvider);
        var state = new ResolveState(configuredServices, configuredClientNames);

        var httpClientFactoryType = context.Compilation.GetTypeByMetadataName(HttpClientFactoryTypeName);
        var httpClientExtensionsType = context.Compilation.GetTypeByMetadataName(HttpClientExtensionsTypeName);

        context.RegisterSyntaxNodeAction(
            ctx => CollectRegistrations(ctx, state.RegisteredServices, state.RegisteredOpenGenerics),
            SyntaxKind.InvocationExpression);

        context.RegisterSyntaxNodeAction(
            ctx => CollectResolves(ctx, state.ResolveCandidates),
            SyntaxKind.InvocationExpression);

        context.RegisterSyntaxNodeAction(
            ctx => CollectConstructorParameters(ctx, state.ParameterCandidates),
            SyntaxKind.ConstructorDeclaration);

        if (httpClientFactoryType is not null && httpClientExtensionsType is not null)
        {
            context.RegisterSyntaxNodeAction(
                ctx => CollectClientRegistrations(ctx, httpClientExtensionsType, state.RegisteredClientNames),
                SyntaxKind.InvocationExpression);

            context.RegisterSyntaxNodeAction(
                ctx => CollectClientResolves(ctx, httpClientFactoryType, state.ClientResolveCandidates),
                SyntaxKind.InvocationExpression);
        }

        context.RegisterCompilationEndAction(ctx => ReportUnregisteredResolves(ctx, state));
    }

    private static void CollectRegistrations(
        SyntaxNodeAnalysisContext context,
        ConcurrentBag<INamedTypeSymbol> registeredServices,
        ConcurrentBag<string> registeredOpenGenerics)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        var methodName = InvocationNames.GetName(invocation);

        if (methodName is null || !IsRegistrationMethod(methodName))
        {
            return;
        }

        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
            is not IMethodSymbol method)
        {
            return;
        }

        foreach (var typeArgument in method.TypeArguments)
        {
            if (typeArgument is INamedTypeSymbol { Name.Length: > 0 } registeredType)
            {
                registeredServices.Add(registeredType);
            }
        }

        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            if (argument.Expression is TypeOfExpressionSyntax typeOf
                && context.SemanticModel.GetTypeInfo(typeOf.Type, context.CancellationToken).Type
                    is INamedTypeSymbol registeredOpenGeneric)
            {
                registeredOpenGenerics.Add(registeredOpenGeneric.Name);
            }
        }
    }

    private static void CollectResolves(
        SyntaxNodeAnalysisContext context,
        ConcurrentBag<(Location Location, INamedTypeSymbol ServiceType)> resolveCandidates)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        var methodName = InvocationNames.GetName(invocation);

        if (methodName is null || !ResolveMethodNames.Contains(methodName))
        {
            return;
        }

        if (IsInsideRegistrationFactory(invocation))
        {
            return;
        }

        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
                is not IMethodSymbol { TypeArguments.Length: 1 } method
            || method.TypeArguments[0] is not INamedTypeSymbol { Name.Length: > 0 } serviceType)
        {
            return;
        }

        resolveCandidates.Add((invocation.GetLocation(), serviceType));
    }

    private static void CollectConstructorParameters(
        SyntaxNodeAnalysisContext context,
        ConcurrentBag<(Location Location, INamedTypeSymbol ParameterType, INamedTypeSymbol ContainingType)> parameterCandidates)
    {
        var constructor = (ConstructorDeclarationSyntax)context.Node;

        if (constructor.ParameterList is null
            || constructor.Parent is not TypeDeclarationSyntax containingType)
        {
            return;
        }

        if (context.SemanticModel.GetDeclaredSymbol(containingType, context.CancellationToken)
            is not INamedTypeSymbol containingTypeSymbol)
        {
            return;
        }

        foreach (var parameter in constructor.ParameterList.Parameters)
        {
            if (parameter.Type is null)
            {
                continue;
            }

            if (context.SemanticModel.GetTypeInfo(parameter.Type, context.CancellationToken).Type
                    is INamedTypeSymbol { SpecialType: SpecialType.None } parameterType
                && !parameterType.IsValueType)
            {
                parameterCandidates.Add((
                    parameter.GetLocation(),
                    parameterType,
                    containingTypeSymbol));
            }
        }
    }

    private static void CollectClientRegistrations(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol extensionsType,
        ConcurrentBag<string> registeredClientNames)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        if (InvocationNames.GetName(invocation) is not "AddHttpClient")
        {
            return;
        }

        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
                is not IMethodSymbol method
            || !IsDeclaredOn(method, extensionsType))
        {
            return;
        }

        if (!TryGetStringArgument(invocation, method, context.SemanticModel, context.CancellationToken, out var name)
            || name.Length is 0)
        {
            return;
        }

        registeredClientNames.Add(name);
    }

    private static void CollectClientResolves(
        SyntaxNodeAnalysisContext context,
        INamedTypeSymbol factoryType,
        ConcurrentBag<(Location Location, string Name)> clientResolveCandidates)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        if (InvocationNames.GetName(invocation) is not "CreateClient")
        {
            return;
        }

        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol
                is not IMethodSymbol method
            || !IsDeclaredOn(method, factoryType))
        {
            return;
        }

        if (!TryGetStringArgument(invocation, method, context.SemanticModel, context.CancellationToken, out var name)
            || name.Length is 0)
        {
            return;
        }

        clientResolveCandidates.Add((invocation.GetLocation(), name));
    }

    private static bool IsDeclaredOn(IMethodSymbol method, INamedTypeSymbol type)
    {
        return SymbolEqualityComparer.Default.Equals(method.ContainingType, type)
               || (method.ReducedFrom is { } reduced
                   && SymbolEqualityComparer.Default.Equals(reduced.ContainingType, type));
    }

    private static bool TryGetStringArgument(
        InvocationExpressionSyntax invocation,
        IMethodSymbol method,
        SemanticModel semanticModel,
        CancellationToken cancellationToken,
        out string name)
    {
        name = string.Empty;

        if (!method.Parameters.Any(static parameter => parameter.Type.SpecialType is SpecialType.System_String))
        {
            return false;
        }

        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            var constant = semanticModel.GetConstantValue(argument.Expression, cancellationToken);

            if (constant.HasValue && constant.Value is string value)
            {
                name = value;
                return true;
            }
        }

        return false;
    }

    private static void ReportUnregisteredResolves(CompilationAnalysisContext context, ResolveState state)
    {
        var registeredServices = state.RegisteredServices;
        var registeredOpenGenerics = state.RegisteredOpenGenerics;
        var resolveCandidates = state.ResolveCandidates;
        var parameterCandidates = state.ParameterCandidates;
        var configuredServices = state.ConfiguredServices;
        var registeredClientNames = state.RegisteredClientNames;
        var clientResolveCandidates = state.ClientResolveCandidates;
        var registered = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        foreach (var type in registeredServices)
        {
            registered.Add(type);
        }

        var openGenerics = ImmutableHashSet.CreateRange(StringComparer.Ordinal, registeredOpenGenerics);

        foreach (var (location, serviceType) in resolveCandidates)
        {
            if (IsUnregistered(serviceType, registered, openGenerics, configuredServices))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, location, serviceType.Name));
            }
        }

        foreach (var (location, parameterType, containingType) in parameterCandidates)
        {
            if (registered.Contains(containingType)
                && IsUnregistered(parameterType, registered, openGenerics, configuredServices))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, location, parameterType.Name));
            }
        }

        var registeredClientNameSet = ImmutableHashSet.CreateBuilder(StringComparer.Ordinal);
        registeredClientNameSet.UnionWith(registeredClientNames);
        registeredClientNameSet.UnionWith(state.ConfiguredClientNames);

        var unregisteredClientNames = clientResolveCandidates
            .Where(candidate => !registeredClientNameSet.Contains(candidate.Name))
            .GroupBy(static candidate => candidate.Name, StringComparer.Ordinal)
            .Select(static group => group
                .OrderBy(static candidate => candidate.Location.GetLineSpan().Path, StringComparer.Ordinal)
                .ThenBy(static candidate => candidate.Location.SourceSpan.Start)
                .First())
            .OrderBy(static candidate => candidate.Location.GetLineSpan().Path, StringComparer.Ordinal)
            .ThenBy(static candidate => candidate.Location.SourceSpan.Start);

        foreach (var (location, name) in unregisteredClientNames)
        {
            context.ReportDiagnostic(Diagnostic.Create(ClientNameRule, location, name));
        }
    }

    private static bool IsUnregistered(
        INamedTypeSymbol serviceType,
        HashSet<INamedTypeSymbol> registered,
        ImmutableHashSet<string> registeredOpenGenerics,
        ImmutableHashSet<string> configuredServices)
    {
        return !registered.Contains(serviceType)
               && !registeredOpenGenerics.Contains(serviceType.Name)
               && !configuredServices.Contains(serviceType.Name)
               && !FrameworkProvidedServices.Contains(serviceType.Name);
    }

    private static (ImmutableHashSet<string> Services, ImmutableHashSet<string> ClientNames) ReadConfiguredRegistrations(
        AnalyzerConfigOptionsProvider provider)
    {
        var empty = ImmutableHashSet<string>.Empty.WithComparer(StringComparer.Ordinal);
        var options = provider.GlobalOptions;

        if (!options.TryGetValue(RegisteredServicesOptionKey, out var rawValue)
            || string.IsNullOrWhiteSpace(rawValue))
        {
            return (empty, empty);
        }

        var services = ImmutableHashSet.CreateBuilder(StringComparer.Ordinal);
        var clientNames = ImmutableHashSet.CreateBuilder(StringComparer.Ordinal);

        foreach (var entry in rawValue.Split(','))
        {
            var trimmed = entry.Trim();
            if (trimmed.Length is 0)
            {
                continue;
            }

            if (trimmed.StartsWith(HttpClientOptionPrefix, StringComparison.OrdinalIgnoreCase))
            {
                var clientName = trimmed.Substring(HttpClientOptionPrefix.Length).Trim();
                if (clientName.Length > 0)
                {
                    _ = clientNames.Add(clientName);
                }

                continue;
            }

            _ = services.Add(trimmed);
        }

        return (services.ToImmutable(), clientNames.ToImmutable());
    }

    private static bool IsInsideRegistrationFactory(SyntaxNode node)
    {
        var enclosing = node.Ancestors().OfType<AnonymousFunctionExpressionSyntax>().FirstOrDefault();

        return enclosing is not null
               && enclosing.Parent is ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax invocation }
               && InvocationNames.GetName(invocation) is { } methodName
               && IsRegistrationMethod(methodName);
    }

    private static bool IsRegistrationMethod(string methodName)
    {
        return methodName.StartsWith("Add", StringComparison.Ordinal)
               || methodName.StartsWith("TryAdd", StringComparison.Ordinal);
    }

    private sealed class ResolveState
    {
        internal ResolveState(ImmutableHashSet<string> configuredServices, ImmutableHashSet<string> configuredClientNames)
        {
            ConfiguredServices = configuredServices;
            ConfiguredClientNames = configuredClientNames;
        }

        internal ConcurrentBag<INamedTypeSymbol> RegisteredServices { get; } = [];

        internal ConcurrentBag<string> RegisteredOpenGenerics { get; } = [];

        internal ConcurrentBag<(Location Location, INamedTypeSymbol ServiceType)> ResolveCandidates { get; } = [];

        internal ConcurrentBag<(Location Location, INamedTypeSymbol ParameterType, INamedTypeSymbol ContainingType)> ParameterCandidates { get; } = [];

        internal ConcurrentBag<string> RegisteredClientNames { get; } = [];

        internal ConcurrentBag<(Location Location, string Name)> ClientResolveCandidates { get; } = [];

        internal ImmutableHashSet<string> ConfiguredServices { get; }

        internal ImmutableHashSet<string> ConfiguredClientNames { get; }
    }
}
