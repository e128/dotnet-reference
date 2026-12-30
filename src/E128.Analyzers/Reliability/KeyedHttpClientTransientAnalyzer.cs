using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128471: Reports an <c lang="csharp">AddAsKeyed</c> call that registers a keyed
///     <c lang="csharp">HttpClient</c> with the constant lifetime
///     <c lang="csharp">ServiceLifetime.Transient</c>. The container tracks every disposable
///     transient it resolves, so each resolution from a long-lived scope keeps one client and one
///     handler alive until that scope ends.
/// </summary>
/// <remarks>
///     The rule reads the named client builder and the defaults builder from
///     <c lang="csharp">ConfigureHttpClientDefaults</c> alike, because both bind the same extension
///     method. A lifetime that is not a compile-time constant stays silent. The rule offers no code
///     fix: a different lifetime changes how the container shares the client.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class KeyedHttpClientTransientAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128471";

    private const string AddAsKeyedName = "AddAsKeyed";

    private const string HttpClientBuilderExtensionsMetadataName = "Microsoft.Extensions.DependencyInjection.HttpClientBuilderExtensions";

    private const string ServiceLifetimeMetadataName = "Microsoft.Extensions.DependencyInjection.ServiceLifetime";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Keyed HttpClient registered with the Transient lifetime",
        "AddAsKeyed registers the keyed HttpClient as Transient, so the container captures every client and handler it resolves",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "HttpClient and its message handler are disposable. The container keeps every disposable transient " +
        "it resolves until the owning scope ends, so a client resolved repeatedly from the root or a " +
        "long-lived scope leaks memory and escapes handler rotation. Keep the default Scoped lifetime, " +
        "or use Singleton with a SocketsHttpHandler that sets PooledConnectionLifetime.");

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
            if (!SyntaxTokenScan.ContainsAny(start.Compilation, [AddAsKeyedName], start.CancellationToken))
            {
                return;
            }

            var extensions = MetadataTypes.Find(start.Compilation, HttpClientBuilderExtensionsMetadataName);
            var lifetimeTypes = MetadataTypes.Find(start.Compilation, ServiceLifetimeMetadataName);
            if (!MetadataTypes.HasMethod(start.Compilation, HttpClientBuilderExtensionsMetadataName, AddAsKeyedName)
                || ReadTransientValue(lifetimeTypes) is not { } transient)
            {
                return;
            }

            start.RegisterOperationAction(
                operationContext => AnalyzeInvocation(operationContext, extensions, lifetimeTypes, transient),
                OperationKind.Invocation);
        });
    }

    private static void AnalyzeInvocation(
        OperationAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> extensions,
        ImmutableArray<INamedTypeSymbol> lifetimeTypes,
        object transient)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (!string.Equals(method.Name, AddAsKeyedName, StringComparison.Ordinal)
            || !MetadataTypes.Contains(extensions, method.ContainingType))
        {
            return;
        }

        foreach (var argument in invocation.Arguments)
        {
            if (argument.ArgumentKind is ArgumentKind.DefaultValue
                || argument.Parameter is not { } parameter
                || !MetadataTypes.Contains(lifetimeTypes, parameter.Type)
                || OperationUnwrapper.Conversions(argument.Value).ConstantValue is not { HasValue: true } constant
                || !Equals(constant.Value, transient))
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(Rule, argument.Value.Syntax.GetLocation()));
        }
    }

    private static object? ReadTransientValue(ImmutableArray<INamedTypeSymbol> lifetimeTypes)
    {
        foreach (var lifetimeType in lifetimeTypes)
        {
            foreach (var member in lifetimeType.GetMembers("Transient"))
            {
                if (member is IFieldSymbol { HasConstantValue: true } field)
                {
                    return field.ConstantValue;
                }
            }
        }

        return null;
    }
}
