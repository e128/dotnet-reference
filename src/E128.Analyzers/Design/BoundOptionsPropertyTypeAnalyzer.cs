using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Design;

/// <summary>
///     E128421: A property on a configuration-bound options type has a type that the configuration
///     binder cannot convert from a value or bind as a complex type. The binder then leaves the
///     property at its default value and ignores the configuration key.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BoundOptionsPropertyTypeAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128421";

    private const string OptionsBuilderMetadataName = "Microsoft.Extensions.Options.OptionsBuilder`1";

    private const string ConfigureExtensionsMetadataName =
        "Microsoft.Extensions.DependencyInjection.OptionsConfigurationServiceCollectionExtensions";

    private const string TypeConverterAttributeMetadataName = "System.ComponentModel.TypeConverterAttribute";

    private static readonly ImmutableArray<string> KnownScalarMetadataNames =
    [
        "System.DateTime",
        "System.DateTimeOffset",
        "System.TimeSpan",
        "System.Guid",
        "System.Uri",
        "System.Version"
    ];

    private static readonly ImmutableHashSet<SpecialType> PrimitiveOrStringSpecialTypes = ImmutableHashSet.Create(
        SpecialType.System_Boolean,
        SpecialType.System_Char,
        SpecialType.System_SByte,
        SpecialType.System_Byte,
        SpecialType.System_Int16,
        SpecialType.System_UInt16,
        SpecialType.System_Int32,
        SpecialType.System_UInt32,
        SpecialType.System_Int64,
        SpecialType.System_UInt64,
        SpecialType.System_Decimal,
        SpecialType.System_Single,
        SpecialType.System_Double,
        SpecialType.System_String,
        SpecialType.System_Object);

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Bound options property type is not configuration-bindable",
        "Property '{0}' on bound options type '{1}' has type '{2}': the configuration binder cannot convert or bind it",
        "E128-Design",
        DiagnosticSeverity.Warning,
        true,
        "The configuration binder converts a scalar value through a type converter and binds a complex type through its settable properties or constructor. Use a bindable primitive type and map it at the boundary, add a TypeConverter to the type, or expose the value as a complex section.");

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
                    ["Bind", "BindConfiguration", "Configure"],
                    start.CancellationToken))
            {
                return;
            }

            var optionsBuilder = start.Compilation.GetTypeByMetadataName(OptionsBuilderMetadataName);
            var configureExtensions = start.Compilation.GetTypeByMetadataName(ConfigureExtensionsMetadataName);

            if (optionsBuilder is null && configureExtensions is null)
            {
                return;
            }

            var converterAttribute = start.Compilation.GetTypeByMetadataName(TypeConverterAttributeMetadataName);
            var scalars = ImmutableArray.CreateBuilder<INamedTypeSymbol>();
            foreach (var metadataName in KnownScalarMetadataNames)
            {
                if (start.Compilation.GetTypeByMetadataName(metadataName) is { } scalar)
                {
                    scalars.Add(scalar);
                }
            }

            var knownScalars = scalars.ToImmutable();
            var reported = new ConcurrentDictionary<IPropertySymbol, bool>(SymbolEqualityComparer.Default);

            start.RegisterOperationAction(
                operation => Analyze(operation, optionsBuilder, configureExtensions, converterAttribute, knownScalars, reported),
                OperationKind.Invocation);
        });
    }

    private static void Analyze(
        OperationAnalysisContext context,
        INamedTypeSymbol? optionsBuilder,
        INamedTypeSymbol? configureExtensions,
        INamedTypeSymbol? converterAttribute,
        ImmutableArray<INamedTypeSymbol> knownScalars,
        ConcurrentDictionary<IPropertySymbol, bool> reported)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var optionsType = ResolveOptionsType(invocation, optionsBuilder, configureExtensions);

        if (optionsType is null)
        {
            return;
        }

        foreach (var property in optionsType.GetMembers().OfType<IPropertySymbol>())
        {
            if (!IsBoundProperty(property)
                || IsBindableType(property.Type, converterAttribute, knownScalars)
                || !reported.TryAdd(property, true))
            {
                continue;
            }

            var location = property.Locations.FirstOrDefault(static candidate => candidate.IsInSource);
            if (location is null)
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                Rule,
                location,
                property.Name,
                optionsType.Name,
                property.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
        }
    }

    private static bool IsBoundProperty(IPropertySymbol property)
    {
        return property.DeclaredAccessibility is Accessibility.Public
               && !property.IsStatic
               && !property.IsIndexer
               && property.SetMethod is { DeclaredAccessibility: Accessibility.Public }
               && property.GetMethod is null or { DeclaredAccessibility: Accessibility.Public };
    }

    private static bool IsBindableType(
        ITypeSymbol type,
        INamedTypeSymbol? converterAttribute,
        ImmutableArray<INamedTypeSymbol> knownScalars)
    {
        type = TypeSymbols.UnwrapNullable(type);

        return IsIgnoredTypeKind(type.TypeKind)
               || IsBuiltInBindable(type, knownScalars)
               || IsCollectionLike(type)
               || HasTypeConverterAttribute(type, converterAttribute)
               || FrameworkAssemblyIdentity.IsFrameworkAssembly(type.ContainingAssembly)
               || IsComplexBindable(type);
    }

    private static bool IsIgnoredTypeKind(TypeKind kind)
    {
        return kind is TypeKind.Error
            or TypeKind.Dynamic
            or TypeKind.TypeParameter
            or TypeKind.Pointer
            or TypeKind.FunctionPointer;
    }

    private static bool IsBuiltInBindable(ITypeSymbol type, ImmutableArray<INamedTypeSymbol> knownScalars)
    {
        return PrimitiveOrStringSpecialTypes.Contains(type.SpecialType)
               || type.TypeKind is TypeKind.Enum
               || IsKnownScalar(type, knownScalars);
    }

    private static bool IsKnownScalar(ITypeSymbol type, ImmutableArray<INamedTypeSymbol> knownScalars)
    {
        foreach (var scalar in knownScalars)
        {
            if (SymbolEqualityComparer.Default.Equals(scalar, type))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCollectionLike(ITypeSymbol type)
    {
        return type is IArrayTypeSymbol || IsCollection(type);
    }

    private static bool IsCollection(ITypeSymbol type)
    {
        if (type.SpecialType is SpecialType.System_Collections_IEnumerable)
        {
            return true;
        }

        foreach (var implemented in type.AllInterfaces)
        {
            if (implemented.SpecialType is SpecialType.System_Collections_IEnumerable
                || implemented.OriginalDefinition.SpecialType is SpecialType.System_Collections_Generic_IEnumerable_T)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasTypeConverterAttribute(ITypeSymbol type, INamedTypeSymbol? converterAttribute)
    {
        if (converterAttribute is null)
        {
            return false;
        }

        for (var current = type; current is not null; current = current.BaseType)
        {
            if (HasTypeConverterAttributeOn(current, converterAttribute))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasTypeConverterAttributeOn(ITypeSymbol type, INamedTypeSymbol converterAttribute)
    {
        foreach (var attribute in type.GetAttributes())
        {
            if (attribute.AttributeClass is { } attributeClass
                && TypeSymbols.DerivesFrom(attributeClass, converterAttribute))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsComplexBindable(ITypeSymbol type)
    {
        if (type is not INamedTypeSymbol named || named.TypeKind is not (TypeKind.Class or TypeKind.Struct))
        {
            return false;
        }

        var hasPublicParameterizedConstructor = HasPublicConstructor(named, requiresParameters: true);

        if (named.TypeKind is TypeKind.Struct)
        {
            return HasPublicSettableProperty(named)
                   || (named.IsRecord && hasPublicParameterizedConstructor);
        }

        if (named.IsAbstract)
        {
            return false;
        }

        if (hasPublicParameterizedConstructor)
        {
            return true;
        }

        return HasPublicConstructor(named, requiresParameters: false) && HasPublicSettableProperty(named);
    }

    private static bool HasPublicConstructor(INamedTypeSymbol type, bool requiresParameters)
    {
        foreach (var constructor in type.InstanceConstructors)
        {
            if (constructor.DeclaredAccessibility is Accessibility.Public
                && constructor.Parameters.IsEmpty != requiresParameters)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasPublicSettableProperty(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (HasPublicSettablePropertyOn(current))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasPublicSettablePropertyOn(INamedTypeSymbol type)
    {
        foreach (var property in type.GetMembers().OfType<IPropertySymbol>())
        {
            if (!property.IsStatic
                && !property.IsIndexer
                && property.SetMethod is { DeclaredAccessibility: Accessibility.Public })
            {
                return true;
            }
        }

        return false;
    }

    private static INamedTypeSymbol? ResolveOptionsType(
        IInvocationOperation invocation,
        INamedTypeSymbol? optionsBuilder,
        INamedTypeSymbol? configureExtensions)
    {
        var method = invocation.TargetMethod;

        if (IsBind(method.Name))
        {
            return ResolveFromBuilder(invocation, optionsBuilder);
        }

        return IsConfigure(method, configureExtensions)
            ? method.TypeArguments[0] as INamedTypeSymbol
            : null;
    }

    private static bool IsBind(string name)
    {
        return string.Equals(name, "Bind", StringComparison.Ordinal)
               || string.Equals(name, "BindConfiguration", StringComparison.Ordinal);
    }

    private static INamedTypeSymbol? ResolveFromBuilder(
        IInvocationOperation invocation,
        INamedTypeSymbol? optionsBuilder)
    {
        var receiver = invocation.TargetMethod.IsExtensionMethod && !invocation.Arguments.IsEmpty
            ? invocation.Arguments[0].Value
            : invocation.Instance;

        if (receiver?.Type is not INamedTypeSymbol builderType
            || optionsBuilder is null
            || !SymbolEqualityComparer.Default.Equals(builderType.OriginalDefinition, optionsBuilder)
            || builderType.TypeArguments.Length is not 1)
        {
            return null;
        }

        return builderType.TypeArguments[0] as INamedTypeSymbol;
    }

    private static bool IsConfigure(IMethodSymbol method, INamedTypeSymbol? configureExtensions)
    {
        return string.Equals(method.Name, "Configure", StringComparison.Ordinal)
               && configureExtensions is not null
               && SymbolEqualityComparer.Default.Equals(method.ContainingType, configureExtensions)
               && method.TypeArguments.Length is 1;
    }
}
