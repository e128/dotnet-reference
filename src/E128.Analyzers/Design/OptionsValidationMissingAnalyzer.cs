using System;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Design;

/// <summary>
///     E128179: Flags an options registration that binds configuration with no validation call in the same
///     statement chain. A registration with no validation accepts a missing or malformed configuration value,
///     and the application fails later, at the point of use.
/// </summary>
/// <remarks>
///     The rule covers <c lang="csharp">services.AddOptions&lt;T&gt;().Bind(...)</c>,
///     <c lang="csharp">services.AddOptions&lt;T&gt;().BindConfiguration(...)</c>, and
///     <c lang="csharp">services.Configure&lt;T&gt;(configuration)</c>. It reports the registration call
///     (<c lang="csharp">AddOptions</c> or <c lang="csharp">Configure</c>). A bare
///     <c lang="csharp">services.AddOptions&lt;T&gt;()</c> carries no configuration source, and
///     <c lang="csharp">PostConfigure</c> is a different shape, so the rule skips both. The rule matches the
///     receiver chain through the framework extension method symbols, so it stays silent on a user type that
///     reuses a method name. A separate <c lang="csharp">IValidateOptions&lt;T&gt;</c> registration for the
///     same options type in the same member or file also clears the report, because that validator runs for
///     the bound options. The report covers every shape. The code fixer registers only for an options type
///     that carries an attribute derived from
///     <c lang="csharp">System.ComponentModel.DataAnnotations.ValidationAttribute</c>, and the fixer carries
///     that fact in the diagnostic properties.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class OptionsValidationMissingAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128179";

    internal const string HasValidationAttributesPropertyName = "HasValidationAttributes";

    private const string ServiceCollectionExtensionsMetadataName = "Microsoft.Extensions.DependencyInjection.OptionsServiceCollectionExtensions";

    private const string ConfigurationExtensionsMetadataName = "Microsoft.Extensions.DependencyInjection.OptionsConfigurationServiceCollectionExtensions";
    private const string ServiceCollectionMetadataName = "Microsoft.Extensions.DependencyInjection.IServiceCollection";
    private const string ConfigurationMetadataName = "Microsoft.Extensions.Configuration.IConfiguration";
    private const string OptionsBuilderMetadataName = "Microsoft.Extensions.Options.OptionsBuilder`1";
    private const string ValidateOptionsMetadataName = "Microsoft.Extensions.Options.IValidateOptions`1";
    private const string ValidationAttributeMetadataName = "System.ComponentModel.DataAnnotations.ValidationAttribute";

    private static readonly ImmutableArray<string> BuilderExtensionMetadataNames =
    [
        "Microsoft.Extensions.DependencyInjection.OptionsBuilderConfigurationExtensions",
        "Microsoft.Extensions.DependencyInjection.OptionsBuilderExtensions",
        "Microsoft.Extensions.DependencyInjection.OptionsBuilderDataAnnotationsExtensions",
        "Microsoft.Extensions.Options.OptionsBuilderExtensions"
    ];

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Options registration binds configuration with no validation",
        "Options type '{0}' is bound from configuration with no validation call",
        "E128-Design",
        DiagnosticSeverity.Warning,
        true,
        "An options registration that binds configuration with no Validate, ValidateDataAnnotations, " +
        "ValidateOnStart, ValidateEagerly, or ValidateAllProperties call accepts a missing or malformed " +
        "configuration value. The application then fails later, at the point of use. Add a validation call " +
        "to the same registration chain.");

    private static readonly ImmutableDictionary<string, string?> ValidationAttributesProperties =
        ImmutableDictionary<string, string?>.Empty.Add(HasValidationAttributesPropertyName, "true");

    private static readonly ImmutableArray<string> RegistrationTokens = ["AddOptions", "Configure"];

    private static readonly ImmutableHashSet<string> RegistrationMethodNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "AddOptions",
        "Configure");

    private static readonly ImmutableHashSet<string> BindMethodNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Bind",
        "BindConfiguration");

    private static readonly ImmutableHashSet<string> ValidationMethodNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Validate",
        "ValidateDataAnnotations",
        "ValidateOnStart",
        "ValidateEagerly",
        "ValidateAllProperties");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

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
        if (!SyntaxTokenScan.ContainsAny(context.Compilation, RegistrationTokens, context.CancellationToken))
        {
            return;
        }

        var serviceCollectionExtensions = MetadataTypes.Find(context.Compilation, ServiceCollectionExtensionsMetadataName)
            .AddRange(MetadataTypes.Find(context.Compilation, ConfigurationExtensionsMetadataName));
        if (serviceCollectionExtensions.IsEmpty)
        {
            return;
        }

        var validationAttributeType = context.Compilation.GetTypeByMetadataName(ValidationAttributeMetadataName);

        var serviceCollectionType = context.Compilation.GetTypeByMetadataName(ServiceCollectionMetadataName);
        var configurationType = context.Compilation.GetTypeByMetadataName(ConfigurationMetadataName);
        var optionsBuilderType = context.Compilation.GetTypeByMetadataName(OptionsBuilderMetadataName);
        var validateOptionsType = context.Compilation.GetTypeByMetadataName(ValidateOptionsMetadataName);

        var builderExtensionTypes = BuilderExtensionMetadataNames
            .SelectMany(metadataName => MetadataTypes.Find(context.Compilation, metadataName))
            .ToImmutableArray();

        var types = new RuleTypes(
            serviceCollectionExtensions,
            serviceCollectionType,
            configurationType,
            optionsBuilderType,
            validateOptionsType,
            builderExtensionTypes);

        context.RegisterSyntaxNodeAction(
            nodeContext => AnalyzeInvocation(nodeContext, in types, validationAttributeType),
            SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, in RuleTypes types, INamedTypeSymbol? validationAttributeType)
    {
        var outermost = (InvocationExpressionSyntax)context.Node;

        if (outermost.Parent is MemberAccessExpressionSyntax access && ReferenceEquals(access.Expression, outermost))
        {
            return;
        }

        if (!ChainMentionsRegistration(outermost)
            || !TryFindRegistration(
                outermost,
                in types,
                context.SemanticModel,
                context.CancellationToken,
                out var registration,
                out var registrationMethod))
        {
            return;
        }

        if (HasSeparateValidator(
                registration,
                registrationMethod.TypeArguments[0],
                types.ValidateOptions,
                types.ServiceCollection,
                context.SemanticModel,
                context.CancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            registration.GetLocation(),
            PropertiesFor(HasValidationAttributes(registrationMethod.TypeArguments[0], validationAttributeType)),
            registrationMethod.TypeArguments[0].Name));
    }

    private static ImmutableDictionary<string, string?> PropertiesFor(bool hasValidationAttributes)
    {
        return hasValidationAttributes
            ? ValidationAttributesProperties
            : [];
    }

    /// <summary>
    ///     True when the options type carries an attribute whose type derives from
    ///     <c lang="csharp">ValidationAttribute</c>. The fact enables the code fixer, so it travels
    ///     on the diagnostic instead of a second symbol walk in the fixer.
    /// </summary>
    private static bool HasValidationAttributes(ITypeSymbol optionsType, INamedTypeSymbol? validationAttributeType)
    {
        if (validationAttributeType is null)
        {
            return false;
        }

        foreach (var attribute in optionsType.GetAttributes())
        {
            if (attribute.AttributeClass is { } attributeClass
                && DerivesFromValidationAttribute(attributeClass, validationAttributeType))
            {
                return true;
            }
        }

        return false;
    }

    private static bool DerivesFromValidationAttribute(INamedTypeSymbol attributeClass, INamedTypeSymbol validationAttributeType)
    {
        for (var current = attributeClass; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, validationAttributeType))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Finds the options registration in the chain and checks that it reads a configuration
    ///     source. A validation call in the chain clears the report.
    /// </summary>
    private static bool TryFindRegistration(
        InvocationExpressionSyntax outermost,
        in RuleTypes types,
        SemanticModel model,
        CancellationToken cancellationToken,
        [NotNullWhen(true)] out InvocationExpressionSyntax? registration,
        [NotNullWhen(true)] out IMethodSymbol? registrationMethod)
    {
        registration = null;
        registrationMethod = null;

        var registrationBindsConfiguration = false;
        var hasBind = false;

        ExpressionSyntax? current = outermost;
        while (current is InvocationExpressionSyntax invocation)
        {
            var (kind, method, bindsConfiguration) = ClassifyInvocation(invocation, in types, model, cancellationToken);
            if (kind is ChainCall.Validation)
            {
                return false;
            }

            if (kind is ChainCall.Registration && registration is null)
            {
                registration = invocation;
                registrationMethod = method;
                registrationBindsConfiguration = bindsConfiguration;
            }
            else if (kind is ChainCall.Bind)
            {
                hasBind = true;
            }

            current = NextInChain(invocation);
        }

        return registration is not null
               && registrationMethod is not null
               && registrationMethod.TypeArguments.Length is 1
               && HasConfigurationSource(hasBind, registrationBindsConfiguration);
    }

    private static bool HasConfigurationSource(bool hasBind, bool registrationBindsConfiguration)
    {
        return hasBind || registrationBindsConfiguration;
    }

    private static (ChainCall Kind, IMethodSymbol? Method, bool BindsConfiguration) ClassifyInvocation(
        InvocationExpressionSyntax invocation,
        in RuleTypes types,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method)
        {
            return (ChainCall.Other, null, false);
        }

        if (IsValidationCall(method, types.OptionsBuilder, types.BuilderExtensions))
        {
            return (ChainCall.Validation, method, false);
        }

        if (MetadataTypes.Contains(types.ServiceCollectionExtensions, method.ContainingType)
            && IsOptionsRegistration(method, types.ServiceCollection, types.Configuration, out var bindsConfiguration))
        {
            return (ChainCall.Registration, method, bindsConfiguration);
        }

        return (IsBindCall(method, types.BuilderExtensions) ? ChainCall.Bind : ChainCall.Other, method, false);
    }

    private static ExpressionSyntax? NextInChain(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression is MemberAccessExpressionSyntax member ? member.Expression : null;
    }

    private enum ChainCall
    {
        Other = 0,
        Validation = 1,
        Registration = 2,
        Bind = 3,
    }

    private readonly struct RuleTypes : IEquatable<RuleTypes>
    {
        private const int HashPrime = 31;

        internal RuleTypes(
            ImmutableArray<INamedTypeSymbol> serviceCollectionExtensions,
            INamedTypeSymbol? serviceCollection,
            INamedTypeSymbol? configuration,
            INamedTypeSymbol? optionsBuilder,
            INamedTypeSymbol? validateOptions,
            ImmutableArray<INamedTypeSymbol> builderExtensions)
        {
            ServiceCollectionExtensions = serviceCollectionExtensions;
            ServiceCollection = serviceCollection;
            Configuration = configuration;
            OptionsBuilder = optionsBuilder;
            ValidateOptions = validateOptions;
            BuilderExtensions = builderExtensions;
        }

        internal ImmutableArray<INamedTypeSymbol> ServiceCollectionExtensions { get; }

        internal INamedTypeSymbol? ServiceCollection { get; }

        internal INamedTypeSymbol? Configuration { get; }

        internal INamedTypeSymbol? OptionsBuilder { get; }

        internal INamedTypeSymbol? ValidateOptions { get; }

        internal ImmutableArray<INamedTypeSymbol> BuilderExtensions { get; }

        public static bool operator ==(RuleTypes left, RuleTypes right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(RuleTypes left, RuleTypes right)
        {
            return !left.Equals(right);
        }

        public bool Equals(RuleTypes other)
        {
            return SymbolEqualityComparer.Default.Equals(ServiceCollection, other.ServiceCollection)
                   && SymbolEqualityComparer.Default.Equals(Configuration, other.Configuration)
                   && SymbolEqualityComparer.Default.Equals(OptionsBuilder, other.OptionsBuilder)
                   && SymbolEqualityComparer.Default.Equals(ValidateOptions, other.ValidateOptions)
                   && SameSymbols(ServiceCollectionExtensions, other.ServiceCollectionExtensions)
                   && SameSymbols(BuilderExtensions, other.BuilderExtensions);
        }

        public override bool Equals([NotNullWhen(true)] object? obj)
        {
            return obj is RuleTypes other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = SymbolHash(ServiceCollection);
                hash = (hash * HashPrime) + SymbolHash(Configuration);
                hash = (hash * HashPrime) + SymbolHash(OptionsBuilder);
                hash = (hash * HashPrime) + SymbolHash(ValidateOptions);
                hash = (hash * HashPrime) + (ServiceCollectionExtensions.IsDefault ? 0 : ServiceCollectionExtensions.Length);

                return (hash * HashPrime) + (BuilderExtensions.IsDefault ? 0 : BuilderExtensions.Length);
            }
        }

        public override string ToString()
        {
            return nameof(RuleTypes);
        }

        private static int SymbolHash(ISymbol? symbol)
        {
            return symbol is null ? 0 : SymbolEqualityComparer.Default.GetHashCode(symbol);
        }

        private static bool SameSymbols(ImmutableArray<INamedTypeSymbol> left, ImmutableArray<INamedTypeSymbol> right)
        {
            if (left.IsDefault || right.IsDefault)
            {
                return left.IsDefault && right.IsDefault;
            }

            if (left.Length != right.Length)
            {
                return false;
            }

            for (var index = 0; index < left.Length; index++)
            {
                if (!SymbolEqualityComparer.Default.Equals(left[index], right[index]))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    ///     True when the same member, or failing that the same file, registers an
    ///     <c lang="csharp">IValidateOptions&lt;T&gt;</c> implementation for the options type.
    /// </summary>
    private static bool HasSeparateValidator(
        InvocationExpressionSyntax registration,
        ITypeSymbol optionsType,
        INamedTypeSymbol? validateOptionsType,
        INamedTypeSymbol? serviceCollectionType,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (validateOptionsType is null || serviceCollectionType is null)
        {
            return false;
        }

        var member = registration.FirstAncestorOrSelf<MemberDeclarationSyntax>();
        if (member is not null
            && ContainsValidatorRegistration(
                member,
                optionsType,
                validateOptionsType,
                serviceCollectionType,
                model,
                cancellationToken))
        {
            return true;
        }

        var root = registration.SyntaxTree.GetRoot(cancellationToken);

        return !ReferenceEquals(root, member)
               && ContainsValidatorRegistration(
                   root,
                   optionsType,
                   validateOptionsType,
                   serviceCollectionType,
                   model,
                   cancellationToken);
    }

    private static bool ContainsValidatorRegistration(
        SyntaxNode scope,
        ITypeSymbol optionsType,
        INamedTypeSymbol validateOptionsType,
        INamedTypeSymbol serviceCollectionType,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        foreach (var invocation in scope.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (invocation.Expression is not MemberAccessExpressionSyntax access
                || !SymbolEqualityComparer.Default.Equals(
                    model.GetTypeInfo(access.Expression, cancellationToken).Type,
                    serviceCollectionType)
                || model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method)
            {
                continue;
            }

            foreach (var typeArgument in method.TypeArguments)
            {
                if (typeArgument is INamedTypeSymbol { TypeArguments.Length: 1 } named
                    && SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, validateOptionsType)
                    && SymbolEqualityComparer.Default.Equals(named.TypeArguments[0], optionsType))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool ChainMentionsRegistration(InvocationExpressionSyntax outermost)
    {
        ExpressionSyntax? current = outermost;
        while (current is InvocationExpressionSyntax invocation)
        {
            var name = InvocationNames.GetName(invocation);

            if (name is not null && RegistrationMethodNames.Contains(name))
            {
                return true;
            }

            current = invocation.Expression is MemberAccessExpressionSyntax memberAccess
                ? memberAccess.Expression
                : null;
        }

        return false;
    }

    private static bool IsOptionsRegistration(
        IMethodSymbol method,
        INamedTypeSymbol? serviceCollectionType,
        INamedTypeSymbol? configurationType,
        out bool bindsConfiguration)
    {
        bindsConfiguration = false;

        if (string.Equals(method.Name, "AddOptions", StringComparison.Ordinal))
        {
            return method.Parameters.Length is 0
                || (method.Parameters.Length is 1
                    && SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, serviceCollectionType));
        }

        if (!string.Equals(method.Name, "Configure", StringComparison.Ordinal))
        {
            return false;
        }

        bindsConfiguration = HasConfigurationParameter(method, configurationType);

        return bindsConfiguration;
    }

    private static bool HasConfigurationParameter(IMethodSymbol method, INamedTypeSymbol? configurationType)
    {
        if (configurationType is null)
        {
            return false;
        }

        foreach (var parameter in method.Parameters)
        {
            if (SymbolEqualityComparer.Default.Equals(parameter.Type, configurationType))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsBindCall(IMethodSymbol method, ImmutableArray<INamedTypeSymbol> builderExtensionTypes)
    {
        return BindMethodNames.Contains(method.Name)
            && MetadataTypes.Contains(builderExtensionTypes, method.ContainingType);
    }

    private static bool IsValidationCall(
        IMethodSymbol method,
        INamedTypeSymbol? optionsBuilderType,
        ImmutableArray<INamedTypeSymbol> builderExtensionTypes)
    {
        if (!ValidationMethodNames.Contains(method.Name))
        {
            return false;
        }

        return (optionsBuilderType is not null
                && SymbolEqualityComparer.Default.Equals(method.ContainingType.OriginalDefinition, optionsBuilderType))
            || MetadataTypes.Contains(builderExtensionTypes, method.ContainingType);
    }
}
