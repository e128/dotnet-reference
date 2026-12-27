using System;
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
///     E128431: Reports a source-generated <c lang="csharp">JsonSerializerContext</c> registered by
///     <c lang="csharp">ConfigureHttpJsonOptions</c> whose generated options do not match the HTTP
///     JSON options. The mismatch disables the generated serialization fast path.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class JsonContextHttpOptionsAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128431";

    private const string ConfigureHttpJsonOptionsName = "ConfigureHttpJsonOptions";

    private const string HttpJsonExtensionsMetadataName = "Microsoft.Extensions.DependencyInjection.HttpJsonServiceExtensions";

    private const string JsonOptionsMetadataName = "Microsoft.AspNetCore.Http.Json.JsonOptions";

    private const string JsonSerializerContextMetadataName = "System.Text.Json.Serialization.JsonSerializerContext";

    private const string JsonSerializableMetadataName = "System.Text.Json.Serialization.JsonSerializableAttribute";

    private const string JsonSourceGenerationOptionsMetadataName = "System.Text.Json.Serialization.JsonSourceGenerationOptionsAttribute";

    private const string JsonSerializerDefaultsMetadataName = "System.Text.Json.JsonSerializerDefaults";

    private const string JsonKnownNamingPolicyMetadataName = "System.Text.Json.Serialization.JsonKnownNamingPolicy";

    private const string JsonIgnoreConditionMetadataName = "System.Text.Json.Serialization.JsonIgnoreCondition";

    private const string PropertyNamingPolicyName = "PropertyNamingPolicy";

    private const string DefaultIgnoreConditionName = "DefaultIgnoreCondition";

    private const string RespectNullableAnnotationsName = "RespectNullableAnnotations";

    private const string IgnoreReadOnlyFieldsName = "IgnoreReadOnlyFields";

    private const string IgnoreReadOnlyPropertiesName = "IgnoreReadOnlyProperties";

    private const string IncludeFieldsName = "IncludeFields";

    private const string WebMemberName = "Web";

    private const string GeneralMemberName = "General";

    private const string CamelCaseMemberName = "CamelCase";

    private const string NeverMemberName = "Never";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "JSON source context mismatches HTTP JSON options",
        "JSON source context '{0}' does not match the HTTP JSON options: {1}",
        "E128-Reliability",
        DiagnosticSeverity.Warning,
        true,
        "A source-generated JSON context registered by ConfigureHttpJsonOptions disables the generated " +
        "serialization fast path when its options differ from the HTTP JSON options. " +
        "Align the context options with the HTTP JSON options.");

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
            if (!SyntaxTokenScan.ContainsAny(start.Compilation, [ConfigureHttpJsonOptionsName], start.CancellationToken))
            {
                return;
            }

            var types = new Types(start.Compilation);
            if (!types.HasSurface)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeInvocation(nodeContext, types),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, Types types)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (!IsConfigureCall(context, invocation, types))
        {
            return;
        }

        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            AnalyzeOptionsArgument(context, argument, types);
        }
    }

    private static bool IsConfigureCall(
        SyntaxNodeAnalysisContext context,
        InvocationExpressionSyntax invocation,
        Types types)
    {
        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method)
        {
            return false;
        }

        return string.Equals(method.Name, ConfigureHttpJsonOptionsName, StringComparison.Ordinal)
               && MetadataTypes.Contains(types.HttpJsonExtensions, method.ContainingType);
    }

    private static void AnalyzeOptionsArgument(
        SyntaxNodeAnalysisContext context,
        ArgumentSyntax argument,
        Types types)
    {
        if (argument.Expression is not SimpleLambdaExpressionSyntax and not ParenthesizedLambdaExpressionSyntax)
        {
            return;
        }

        var lambda = (AnonymousFunctionExpressionSyntax)argument.Expression;
        var parameterSymbol = GetParameterSymbol(lambda, context);
        if (parameterSymbol is null
            || !TypeSymbols.IsNamed(parameterSymbol.Type, "JsonOptions", "Microsoft.AspNetCore.Http.Json")
            || !UsesOnlyResolverRegistration(
                lambda,
                parameterSymbol,
                context.SemanticModel,
                context.CancellationToken))
        {
            return;
        }

        ReportContexts(context, lambda, types);
    }

    private static IParameterSymbol? GetParameterSymbol(
        AnonymousFunctionExpressionSyntax lambda,
        SyntaxNodeAnalysisContext context)
    {
        var parameter = GetSingleParameter(lambda);
        return parameter is null
            ? null
            : context.SemanticModel.GetDeclaredSymbol(parameter, context.CancellationToken);
    }

    private static ParameterSyntax? GetSingleParameter(AnonymousFunctionExpressionSyntax lambda)
    {
        if (lambda is SimpleLambdaExpressionSyntax simple)
        {
            return simple.Parameter;
        }

        var parameters = ((ParenthesizedLambdaExpressionSyntax)lambda).ParameterList.Parameters;
        return parameters.Count is 1 ? parameters[0] : null;
    }

    private static bool UsesOnlyResolverRegistration(
        AnonymousFunctionExpressionSyntax lambda,
        IParameterSymbol parameterSymbol,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        foreach (var identifier in lambda.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (IsParameterReference(identifier, parameterSymbol, semanticModel, cancellationToken)
                && !IsAllowedParameterUse(identifier))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsParameterReference(
        IdentifierNameSyntax identifier,
        IParameterSymbol parameterSymbol,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        return SymbolEqualityComparer.Default.Equals(
            semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol,
            parameterSymbol);
    }

    private static bool IsAllowedParameterUse(IdentifierNameSyntax identifier)
    {
        if (identifier.Parent is not MemberAccessExpressionSyntax serializerOptions
            || serializerOptions.Expression != identifier
            || !MemberNameEquals(serializerOptions, "SerializerOptions"))
        {
            return false;
        }

        if (serializerOptions.Parent is not MemberAccessExpressionSyntax member)
        {
            return false;
        }

        return IsResolverMember(member);
    }

    private static bool IsResolverMember(MemberAccessExpressionSyntax member)
    {
        if (MemberNameEquals(member, "TypeInfoResolver"))
        {
            return member.Parent is AssignmentExpressionSyntax assignment
                   && assignment.Left == member
                   && assignment.IsKind(SyntaxKind.SimpleAssignmentExpression);
        }

        if (!MemberNameEquals(member, "TypeInfoResolverChain")
            || member.Parent is not MemberAccessExpressionSyntax methodAccess
            || methodAccess.Expression != member
            || !IsChainMutationName(methodAccess.Name.Identifier.ValueText))
        {
            return false;
        }

        return methodAccess.Parent is InvocationExpressionSyntax;
    }

    private static bool IsChainMutationName(string name)
    {
        return string.Equals(name, "Insert", StringComparison.Ordinal)
               || string.Equals(name, "Add", StringComparison.Ordinal);
    }

    private static void ReportContexts(
        SyntaxNodeAnalysisContext context,
        AnonymousFunctionExpressionSyntax lambda,
        Types types)
    {
        var reported = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        foreach (var memberAccess in lambda.DescendantNodes().OfType<MemberAccessExpressionSyntax>())
        {
            if (!TryGetRegisteredContext(
                    memberAccess,
                    context.SemanticModel,
                    types,
                    context.CancellationToken,
                    out var contextType)
                || contextType is null
                || !reported.Add(contextType)
                || TryGetContextState(contextType, context.SemanticModel.Compilation) is not { } state
                || state.Mismatches.IsEmpty)
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                Rule,
                memberAccess.GetLocation(),
                contextType.Name,
                string.Join(", ", state.Mismatches)));
        }
    }

    private static bool TryGetRegisteredContext(
        MemberAccessExpressionSyntax memberAccess,
        SemanticModel semanticModel,
        Types types,
        CancellationToken cancellationToken,
        out INamedTypeSymbol? contextType)
    {
        contextType = null;
        if (!MemberNameEquals(memberAccess, "Default"))
        {
            return false;
        }

        if (semanticModel.GetSymbolInfo(memberAccess, cancellationToken).Symbol is not IPropertySymbol property)
        {
            return false;
        }

        if (!property.IsStatic
            || property.ContainingType is not { } type)
        {
            return false;
        }

        if (!TypeSymbols.DerivesFromAny(type, types.ContextBase)
            || !HasJsonSerializableAttribute(type, types.JsonSerializable))
        {
            return false;
        }

        contextType = type;
        return true;
    }

    private static bool MemberNameEquals(MemberAccessExpressionSyntax memberAccess, string name)
    {
        return string.Equals(memberAccess.Name.Identifier.ValueText, name, StringComparison.Ordinal);
    }

    private static bool HasJsonSerializableAttribute(
        INamedTypeSymbol type,
        ImmutableArray<INamedTypeSymbol> jsonSerializableTypes)
    {
        foreach (var attribute in type.GetAttributes())
        {
            if (MetadataTypes.Contains(jsonSerializableTypes, attribute.AttributeClass))
            {
                return true;
            }
        }

        return false;
    }
}
