using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace E128.Analyzers.Reliability;

public sealed partial class JsonContextHttpOptionsAnalyzer
{
    internal enum ContextDefaults
    {
        None = 0,
        General = 1,
        Web = 2
    }

    internal sealed class ContextState
    {
        internal ContextState(
            ImmutableArray<string> mismatches,
            AttributeData? optionsAttribute,
            bool fixableByAddingWebDefaults,
            ContextDefaults defaults)
        {
            Mismatches = mismatches;
            OptionsAttribute = optionsAttribute;
            FixableByAddingWebDefaults = fixableByAddingWebDefaults;
            Defaults = defaults;
        }

        internal ImmutableArray<string> Mismatches { get; }

        internal AttributeData? OptionsAttribute { get; }

        internal bool FixableByAddingWebDefaults { get; }

        internal ContextDefaults Defaults { get; }
    }

    private sealed class OptionValues
    {
        internal ContextDefaults Defaults { get; set; }

        internal bool NamingIsCamelCase { get; set; }

        internal bool HasExplicitNamingPolicy { get; set; }

        internal bool IgnoreConditionIsNever { get; set; } = true;

        internal bool RespectNullableAnnotations { get; set; }

        internal bool IgnoreReadOnlyFields { get; set; }

        internal bool IgnoreReadOnlyProperties { get; set; }

        internal bool IncludeFields { get; set; }
    }

    private sealed class EnumValues
    {
        private EnumValues(object? web, object? general, object? camelCase, object? never)
        {
            Web = web;
            General = general;
            CamelCase = camelCase;
            Never = never;
        }

        internal object? Web { get; }

        internal object? General { get; }

        internal object? CamelCase { get; }

        internal object? Never { get; }

        internal static EnumValues? TryRead(Compilation compilation)
        {
            if (!TryGetEnumValue(compilation, JsonSerializerDefaultsMetadataName, WebMemberName, out var web)
                || !TryGetEnumValue(compilation, JsonSerializerDefaultsMetadataName, GeneralMemberName, out var general)
                || !TryGetEnumValue(compilation, JsonKnownNamingPolicyMetadataName, CamelCaseMemberName, out var camelCase)
                || !TryGetEnumValue(compilation, JsonIgnoreConditionMetadataName, NeverMemberName, out var never))
            {
                return null;
            }

            return new EnumValues(web, general, camelCase, never);
        }

        private static bool TryGetEnumValue(
            Compilation compilation,
            string metadataName,
            string memberName,
            out object? value)
        {
            value = null;
            foreach (var type in MetadataTypes.Find(compilation, metadataName))
            {
                foreach (var member in type.GetMembers(memberName))
                {
                    if (member is IFieldSymbol { HasConstantValue: true, ConstantValue: { } constant })
                    {
                        value = constant;
                        return true;
                    }
                }
            }

            return false;
        }
    }

    private sealed class Types
    {
        internal Types(Compilation compilation)
        {
            HttpJsonExtensions = MetadataTypes.Find(compilation, HttpJsonExtensionsMetadataName);
            JsonOptions = MetadataTypes.Find(compilation, JsonOptionsMetadataName);
            ContextBase = MetadataTypes.Find(compilation, JsonSerializerContextMetadataName);
            JsonSerializable = MetadataTypes.Find(compilation, JsonSerializableMetadataName);
            SourceAttribute = MetadataTypes.Find(compilation, JsonSourceGenerationOptionsMetadataName);
        }

        internal ImmutableArray<INamedTypeSymbol> HttpJsonExtensions { get; }

        internal ImmutableArray<INamedTypeSymbol> JsonOptions { get; }

        internal ImmutableArray<INamedTypeSymbol> ContextBase { get; }

        internal ImmutableArray<INamedTypeSymbol> JsonSerializable { get; }

        internal ImmutableArray<INamedTypeSymbol> SourceAttribute { get; }

        internal bool HasSurface =>
            !HttpJsonExtensions.IsEmpty
            && !JsonOptions.IsEmpty
            && !ContextBase.IsEmpty
            && !JsonSerializable.IsEmpty
            && !SourceAttribute.IsEmpty;
    }
}
