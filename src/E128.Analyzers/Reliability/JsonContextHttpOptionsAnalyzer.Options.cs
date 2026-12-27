using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace E128.Analyzers.Reliability;

public sealed partial class JsonContextHttpOptionsAnalyzer
{
    internal static bool TryGetContextState(
        INamedTypeSymbol contextType,
        Compilation compilation,
        out ContextState? state)
    {
        state = null;
        var enumValues = EnumValues.TryRead(compilation);
        if (enumValues is null)
        {
            return false;
        }

        var sourceAttributeTypes = MetadataTypes.Find(compilation, JsonSourceGenerationOptionsMetadataName);
        if (sourceAttributeTypes.IsEmpty
            || !TryFindOptionsAttribute(contextType, sourceAttributeTypes, out var attribute)
            || !TryReadOptions(attribute, enumValues, out var options))
        {
            return false;
        }

        var mismatches = BuildMismatches(options);
        var fixable = IsFixable(options, mismatches);
        state = new ContextState(mismatches, attribute, fixable, options.Defaults);
        return true;
    }

    private static bool TryFindOptionsAttribute(
        INamedTypeSymbol contextType,
        ImmutableArray<INamedTypeSymbol> sourceAttributeTypes,
        out AttributeData? attribute)
    {
        attribute = null;
        foreach (var candidate in contextType.GetAttributes())
        {
            if (!MetadataTypes.Contains(sourceAttributeTypes, candidate.AttributeClass))
            {
                continue;
            }

            if (attribute is not null)
            {
                return false;
            }

            attribute = candidate;
        }

        return true;
    }

    private static bool TryReadOptions(
        AttributeData? attribute,
        EnumValues enumValues,
        out OptionValues options)
    {
        options = new OptionValues();
        if (attribute is null)
        {
            return true;
        }

        return TryReadConstructorDefaults(attribute, enumValues, options)
               && TryReadNamedArguments(attribute, enumValues, options);
    }

    private static bool TryReadConstructorDefaults(
        AttributeData attribute,
        EnumValues enumValues,
        OptionValues options)
    {
        if (attribute.ConstructorArguments.Length is 0)
        {
            return true;
        }

        if (attribute.ConstructorArguments.Length is not 1)
        {
            return false;
        }

        var constructorValue = attribute.ConstructorArguments[0];
        if (constructorValue.Kind is TypedConstantKind.Error || constructorValue.Value is null)
        {
            return false;
        }

        if (Equals(constructorValue.Value, enumValues.Web))
        {
            options.Defaults = ContextDefaults.Web;
            options.NamingIsCamelCase = true;
            return true;
        }

        return Equals(constructorValue.Value, enumValues.General) && SetGeneralDefaults(options);
    }

    private static bool SetGeneralDefaults(OptionValues options)
    {
        options.Defaults = ContextDefaults.General;
        return true;
    }

    private static bool TryReadNamedArguments(
        AttributeData attribute,
        EnumValues enumValues,
        OptionValues options)
    {
        foreach (var namedArgument in attribute.NamedArguments)
        {
            if (namedArgument.Value.Kind is TypedConstantKind.Error
                || !TryApplyNamedArgument(namedArgument.Key, namedArgument.Value, enumValues, options))
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryApplyNamedArgument(
        string key,
        TypedConstant value,
        EnumValues enumValues,
        OptionValues options)
    {
        switch (key)
        {
            case PropertyNamingPolicyName:
                return TryApplyNamingPolicy(value, enumValues, options);

            case DefaultIgnoreConditionName:
                return TryApplyIgnoreCondition(value, enumValues, options);

            default:
                return TryApplyBooleanArgument(key, value, options);
        }
    }

    private static bool TryApplyNamingPolicy(
        TypedConstant value,
        EnumValues enumValues,
        OptionValues options)
    {
        if (value.Value is null)
        {
            return false;
        }

        options.NamingIsCamelCase = Equals(value.Value, enumValues.CamelCase);
        options.HasExplicitNamingPolicy = true;
        return true;
    }

    private static bool TryApplyIgnoreCondition(
        TypedConstant value,
        EnumValues enumValues,
        OptionValues options)
    {
        if (value.Value is null)
        {
            return false;
        }

        options.IgnoreConditionIsNever = Equals(value.Value, enumValues.Never);
        return true;
    }

    private static bool TryApplyBooleanArgument(string key, TypedConstant value, OptionValues options)
    {
        if (!IsBooleanOption(key))
        {
            return true;
        }

        if (!TryReadBool(value, out var result))
        {
            return false;
        }

        switch (key)
        {
            case RespectNullableAnnotationsName:
                options.RespectNullableAnnotations = result;
                return true;

            case IgnoreReadOnlyFieldsName:
                options.IgnoreReadOnlyFields = result;
                return true;

            case IgnoreReadOnlyPropertiesName:
                options.IgnoreReadOnlyProperties = result;
                return true;

            case IncludeFieldsName:
                options.IncludeFields = result;
                return true;

            default:
                return true;
        }
    }

    private static bool IsBooleanOption(string key)
    {
        return string.Equals(key, RespectNullableAnnotationsName, StringComparison.Ordinal)
               || string.Equals(key, IgnoreReadOnlyFieldsName, StringComparison.Ordinal)
               || string.Equals(key, IgnoreReadOnlyPropertiesName, StringComparison.Ordinal)
               || string.Equals(key, IncludeFieldsName, StringComparison.Ordinal);
    }

    private static bool TryReadBool(TypedConstant value, out bool result)
    {
        if (value.Value is bool typed)
        {
            result = typed;
            return true;
        }

        result = false;
        return false;
    }

    private static ImmutableArray<string> BuildMismatches(OptionValues options)
    {
        var mismatches = ImmutableArray.CreateBuilder<string>();
        if (!options.NamingIsCamelCase)
        {
            mismatches.Add(PropertyNamingPolicyName);
        }

        if (!options.IgnoreConditionIsNever)
        {
            mismatches.Add(DefaultIgnoreConditionName);
        }

        if (options.RespectNullableAnnotations)
        {
            mismatches.Add(RespectNullableAnnotationsName);
        }

        if (options.IgnoreReadOnlyFields)
        {
            mismatches.Add(IgnoreReadOnlyFieldsName);
        }

        if (options.IgnoreReadOnlyProperties)
        {
            mismatches.Add(IgnoreReadOnlyPropertiesName);
        }

        if (options.IncludeFields)
        {
            mismatches.Add(IncludeFieldsName);
        }

        return mismatches.ToImmutable();
    }

    private static bool IsFixable(OptionValues options, ImmutableArray<string> mismatches)
    {
        return mismatches.Length is 1
               && string.Equals(mismatches[0], PropertyNamingPolicyName, StringComparison.Ordinal)
               && !options.HasExplicitNamingPolicy
               && options.Defaults is ContextDefaults.None or ContextDefaults.General;
    }
}
