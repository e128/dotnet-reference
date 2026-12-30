using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128472: Reports a converter added to the HTTP JSON serializer options in a lambda that also
///     registers a source-generated <c lang="csharp">JsonSerializerContext</c> and clears the encoder.
///     System.Text.Json uses the generated serialization handler only when the run-time options hold
///     no converter and no encoder, so the converter turns the fast path off for every endpoint.
/// </summary>
/// <remarks>
///     The rule reads a lambda passed to <c lang="csharp">ConfigureHttpJsonOptions</c>,
///     <c lang="csharp">Configure</c>, or <c lang="csharp">PostConfigure</c> whose parameter is the
///     HTTP <c lang="csharp">JsonOptions</c> type. The same lambda must register a context type that
///     carries <c lang="csharp">[JsonSerializable]</c> and assign a null encoder, because the HTTP
///     defaults set an encoder. A converter in a separate configure call, a method group, or a context
///     registered elsewhere stays silent. The rule offers no code fix: removing the converter changes
///     the JSON contract.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HttpJsonFastPathOptionsAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128472";

    private const string SerializerOptionsName = "SerializerOptions";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "HTTP JSON options disable the generated serialization fast path",
        "{0} on the HTTP JSON options disables the source-generated serialization fast path for every endpoint",
        "E128-Performance",
        DiagnosticSeverity.Info,
        true,
        "System.Text.Json uses the serialization handler that the source generator emits only when the run-time " +
        "options hold no converter and no encoder. After the configuration clears the default encoder, one " +
        "converter in SerializerOptions.Converters makes every endpoint fall back to the slower metadata path. Move the " +
        "converter to the context with JsonSourceGenerationOptions or to the type with JsonConverter, or keep it " +
        "and accept the slower path.");

    private static readonly ImmutableHashSet<string> ConfigureMethodNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "ConfigureHttpJsonOptions",
        "Configure",
        "PostConfigure");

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
            if (!SyntaxTokenScan.ContainsAny(start.Compilation, [SerializerOptionsName], start.CancellationToken))
            {
                return;
            }

            var types = new Types(start.Compilation);
            if (!types.HasSurface)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeLambda(nodeContext, types),
                SyntaxKind.SimpleLambdaExpression,
                SyntaxKind.ParenthesizedLambdaExpression);
        });
    }

    private static void AnalyzeLambda(SyntaxNodeAnalysisContext context, Types types)
    {
        var lambda = (AnonymousFunctionExpressionSyntax)context.Node;
        if (HttpOptionsParameter(context, lambda, types) is not { } parameter)
        {
            return;
        }

        var sites = new List<(SyntaxNode Node, string Change)>();
        var registersContext = false;
        var clearsEncoder = false;

        foreach (var node in lambda.DescendantNodes())
        {
            if (node is InvocationExpressionSyntax invocation)
            {
                registersContext |= ReadInvocation(context, invocation, parameter, types, sites);
            }
            else if (node is AssignmentExpressionSyntax assignment && assignment.IsKind(SyntaxKind.SimpleAssignmentExpression))
            {
                registersContext |= ReadAssignment(context, assignment, parameter, types, ref clearsEncoder);
            }
        }

        if (!registersContext || !clearsEncoder)
        {
            return;
        }

        foreach (var (node, change) in sites)
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, node.GetLocation(), change));
        }
    }

    private static IParameterSymbol? HttpOptionsParameter(
        SyntaxNodeAnalysisContext context,
        AnonymousFunctionExpressionSyntax lambda,
        Types types)
    {
        return IsConfigureArgument(lambda)
               && SyntaxBoundary.SingleLambdaParameter(lambda) is { } parameterSyntax
               && context.SemanticModel.GetDeclaredSymbol(parameterSyntax, context.CancellationToken) is { } parameter
               && MetadataTypes.Contains(types.HttpJsonOptions, parameter.Type)
            ? parameter
            : null;
    }

    private static bool IsConfigureArgument(AnonymousFunctionExpressionSyntax lambda)
    {
        return lambda.Parent is ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } }
               && InvocationNames.GetName(invocation) is { } name
               && ConfigureMethodNames.Contains(name);
    }

    private static bool ReadInvocation(
        SyntaxNodeAnalysisContext context,
        InvocationExpressionSyntax invocation,
        IParameterSymbol parameter,
        Types types,
        List<(SyntaxNode Node, string Change)> sites)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax { Expression: MemberAccessExpressionSyntax collection } method
            || !IsListMutation(method.Name.Identifier.ValueText)
            || !IsParameterSerializerOptions(context, collection.Expression, parameter))
        {
            return false;
        }

        var collectionName = collection.Name.Identifier.ValueText;
        if (string.Equals(collectionName, "Converters", StringComparison.Ordinal))
        {
            sites.Add((invocation, "Adding a converter"));
            return false;
        }

        if (!string.Equals(collectionName, "TypeInfoResolverChain", StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            if (IsGeneratedContext(context, argument.Expression, types))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ReadAssignment(
        SyntaxNodeAnalysisContext context,
        AssignmentExpressionSyntax assignment,
        IParameterSymbol parameter,
        Types types,
        ref bool clearsEncoder)
    {
        if (assignment.Left is not MemberAccessExpressionSyntax target
            || !IsParameterSerializerOptions(context, target.Expression, parameter))
        {
            return false;
        }

        var memberName = target.Name.Identifier.ValueText;
        if (string.Equals(memberName, "TypeInfoResolver", StringComparison.Ordinal))
        {
            return IsGeneratedContext(context, assignment.Right, types);
        }

        clearsEncoder = string.Equals(memberName, "Encoder", StringComparison.Ordinal)
            ? context.SemanticModel.GetConstantValue(assignment.Right, context.CancellationToken) is { HasValue: true, Value: null }
            : clearsEncoder;
        return false;
    }

    private static bool IsListMutation(string name)
    {
        return string.Equals(name, "Add", StringComparison.Ordinal)
               || string.Equals(name, "Insert", StringComparison.Ordinal);
    }

    private static bool IsParameterSerializerOptions(
        SyntaxNodeAnalysisContext context,
        ExpressionSyntax expression,
        IParameterSymbol parameter)
    {
        return expression is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver } options
               && string.Equals(options.Name.Identifier.ValueText, SerializerOptionsName, StringComparison.Ordinal)
               && SymbolEqualityComparer.Default.Equals(
                   context.SemanticModel.GetSymbolInfo(receiver, context.CancellationToken).Symbol,
                   parameter);
    }

    private static bool IsGeneratedContext(SyntaxNodeAnalysisContext context, ExpressionSyntax expression, Types types)
    {
        if (context.SemanticModel.GetTypeInfo(expression, context.CancellationToken).Type is not { } type
            || !TypeSymbols.DerivesFromAny(type, types.ContextBase))
        {
            return false;
        }

        foreach (var attribute in type.GetAttributes())
        {
            if (MetadataTypes.Contains(types.JsonSerializable, attribute.AttributeClass))
            {
                return true;
            }
        }

        return false;
    }

    private sealed class Types
    {
        internal Types(Compilation compilation)
        {
            HttpJsonOptions = MetadataTypes.Find(compilation, "Microsoft.AspNetCore.Http.Json.JsonOptions");
            ContextBase = MetadataTypes.Find(compilation, "System.Text.Json.Serialization.JsonSerializerContext");
            JsonSerializable = MetadataTypes.Find(compilation, "System.Text.Json.Serialization.JsonSerializableAttribute");
        }

        internal ImmutableArray<INamedTypeSymbol> HttpJsonOptions { get; }

        internal ImmutableArray<INamedTypeSymbol> ContextBase { get; }

        internal ImmutableArray<INamedTypeSymbol> JsonSerializable { get; }

        internal bool HasSurface => !HttpJsonOptions.IsEmpty && !ContextBase.IsEmpty && !JsonSerializable.IsEmpty;
    }
}
