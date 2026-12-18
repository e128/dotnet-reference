using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Reliability;

/// <summary>
///     E128412: Reports a nullable constructor parameter without a default value on a type that
///     System.Text.Json deserializes with <c lang="csharp">RespectRequiredConstructorParameters</c>
///     enabled. System.Text.Json treats a parameter without a default as required, so a payload
///     that omits the property fails deserialization.
/// </summary>
/// <remarks>
///     The rule collects types from a source-generation context whose
///     <c lang="csharp">JsonSourceGenerationOptions</c> enables the option, and from a
///     <c lang="csharp">JsonSerializer.Deserialize</c> call whose options expression enables the
///     option. It reads a constructed options expression and a local or field initializer. It
///     does not follow an assignment in a method body.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RequiredJsonConstructorParameterAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128412";

    private const string OptionsMetadataName = "System.Text.Json.JsonSerializerOptions";

    private const string SerializerMetadataName = "System.Text.Json.JsonSerializer";

    private const string JsonSerializableMetadataName = "System.Text.Json.Serialization.JsonSerializableAttribute";

    private const string JsonSourceGenerationOptionsMetadataName = "System.Text.Json.Serialization.JsonSourceGenerationOptionsAttribute";

    private const string JsonConstructorMetadataName = "System.Text.Json.Serialization.JsonConstructorAttribute";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Required JSON constructor parameter has no default",
        "Nullable parameter '{0}' of type '{1}' has no default value, so JSON deserialization requires the property",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "System.Text.Json treats a constructor parameter without a default value as required when " +
        "RespectRequiredConstructorParameters is enabled. Give the parameter a default value.",
        customTags: WellKnownDiagnosticTags.CompilationEnd);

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
        context.RegisterCompilationStartAction(OnCompilationStart);
    }

    private static void OnCompilationStart(CompilationStartAnalysisContext context)
    {
        if (!SyntaxTokenScan.ContainsAny(
                context.Compilation,
                ["JsonSerializable", "JsonSourceGenerationOptions", "Deserialize"],
                context.CancellationToken))
        {
            return;
        }

        var optionsTypes = MetadataTypes.Find(context.Compilation, OptionsMetadataName);
        var serializerTypes = MetadataTypes.Find(context.Compilation, SerializerMetadataName);
        var jsonSerializableTypes = MetadataTypes.Find(context.Compilation, JsonSerializableMetadataName);
        var sourceGenerationOptionsTypes = MetadataTypes.Find(
            context.Compilation,
            JsonSourceGenerationOptionsMetadataName);
        var jsonConstructorTypes = MetadataTypes.Find(context.Compilation, JsonConstructorMetadataName);

        if (!SupportsRequiredConstructorOption(optionsTypes, sourceGenerationOptionsTypes))
        {
            return;
        }

        var targets = new ConcurrentBag<INamedTypeSymbol>();

        context.RegisterSymbolAction(
            symbolContext => CollectSourceGeneratedTypes(
                symbolContext,
                jsonSerializableTypes,
                sourceGenerationOptionsTypes,
                targets),
            SymbolKind.NamedType);
        context.RegisterSyntaxNodeAction(
            nodeContext => CollectDeserializedTypes(nodeContext, serializerTypes, optionsTypes, targets),
            SyntaxKind.InvocationExpression);
        context.RegisterCompilationEndAction(
            endContext => Report(endContext, jsonConstructorTypes, targets));
    }

    private static bool SupportsRequiredConstructorOption(
        ImmutableArray<INamedTypeSymbol> optionsTypes,
        ImmutableArray<INamedTypeSymbol> sourceGenerationOptionsTypes)
    {
        return optionsTypes.Any(HasOptionProperty)
               || sourceGenerationOptionsTypes.Any(HasOptionProperty);
    }

    private static bool HasOptionProperty(INamedTypeSymbol type)
    {
        return type.GetMembers(RequiredJsonConstructorParameters.OptionPropertyName)
            .Any(static member => member is IPropertySymbol);
    }

    private static void CollectSourceGeneratedTypes(
        SymbolAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> jsonSerializableTypes,
        ImmutableArray<INamedTypeSymbol> sourceGenerationOptionsTypes,
        ConcurrentBag<INamedTypeSymbol> targets)
    {
        var type = (INamedTypeSymbol)context.Symbol;

        if (type.TypeKind is not (TypeKind.Class or TypeKind.Struct)
            || !HasEnabledOption(type, sourceGenerationOptionsTypes))
        {
            return;
        }

        foreach (var attribute in type.GetAttributes())
        {
            if (!MetadataTypes.Contains(jsonSerializableTypes, attribute.AttributeClass)
                || attribute.ConstructorArguments.Length is not 1
                || attribute.ConstructorArguments[0].Value is not ITypeSymbol serialized)
            {
                continue;
            }

            RequiredJsonConstructorParameters.AddCandidateTypes(serialized, targets);
        }
    }

    private static bool HasEnabledOption(
        INamedTypeSymbol type,
        ImmutableArray<INamedTypeSymbol> sourceGenerationOptionsTypes)
    {
        foreach (var attribute in type.GetAttributes())
        {
            if (!MetadataTypes.Contains(sourceGenerationOptionsTypes, attribute.AttributeClass))
            {
                continue;
            }

            foreach (var argument in attribute.NamedArguments)
            {
                if (string.Equals(
                        argument.Key,
                        RequiredJsonConstructorParameters.OptionPropertyName,
                        StringComparison.Ordinal)
                    && argument.Value.Value is true)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void CollectDeserializedTypes(
        SyntaxNodeAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> serializerTypes,
        ImmutableArray<INamedTypeSymbol> optionsTypes,
        ConcurrentBag<INamedTypeSymbol> targets)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || !MetadataTypes.Contains(serializerTypes, method.ContainingType)
            || !RequiredJsonConstructorParameters.IsDeserializeMethod(method)
            || method.TypeArguments.Length is not 1)
        {
            return;
        }

        if (RequiredJsonConstructorParameters.FindOptionsArgument(invocation, method) is not { } optionsArgument
            || !RequiredJsonConstructorParameters.OptionsRequireRequiredConstructorParameters(
                optionsArgument.Expression,
                context.SemanticModel,
                optionsTypes,
                new HashSet<ISymbol>(SymbolEqualityComparer.Default),
                depth: 0,
                context.CancellationToken))
        {
            return;
        }

        RequiredJsonConstructorParameters.AddCandidateTypes(method.TypeArguments[0], targets);
    }

    private static void Report(
        CompilationAnalysisContext context,
        ImmutableArray<INamedTypeSymbol> jsonConstructorTypes,
        ConcurrentBag<INamedTypeSymbol> targets)
    {
        var seenTypes = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        var seenParameters = new HashSet<IParameterSymbol>(SymbolEqualityComparer.Default);

        foreach (var target in targets)
        {
            if (seenTypes.Add(target))
            {
                ReportTarget(context, target, jsonConstructorTypes, seenParameters);
            }
        }
    }

    private static void ReportTarget(
        CompilationAnalysisContext context,
        INamedTypeSymbol target,
        ImmutableArray<INamedTypeSymbol> jsonConstructorTypes,
        HashSet<IParameterSymbol> seenParameters)
    {
        foreach (var constructor in RequiredJsonConstructorParameters.DeserializationConstructors(
                     target,
                     jsonConstructorTypes))
        {
            ReportConstructor(context, target, constructor, seenParameters);
        }
    }

    private static void ReportConstructor(
        CompilationAnalysisContext context,
        INamedTypeSymbol target,
        IMethodSymbol constructor,
        HashSet<IParameterSymbol> seenParameters)
    {
        foreach (var parameter in constructor.Parameters)
        {
            if (!RequiredJsonConstructorParameters.ShouldReport(parameter)
                || !seenParameters.Add(parameter))
            {
                continue;
            }

            var location = RequiredJsonConstructorParameters.ParameterLocation(parameter, constructor, target);
            if (location is not null)
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, location, parameter.Name, target.Name));
            }
        }
    }
}
