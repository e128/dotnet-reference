using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace E128.Analyzers.Performance;

/// <summary>
///     E128432: Reports a minimal API handler expression that wraps a value in
///     <c lang="csharp">TypedResults.Ok</c>, <c lang="csharp">TypedResults.Json</c>,
///     <c lang="csharp">Results.Ok</c>, or <c lang="csharp">Results.Json</c> with no status,
///     options, or content type argument. Returning the value directly lets the endpoint choose
///     the typed serialization path at build time.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MinimalApiResultWrapperAnalyzer : DiagnosticAnalyzer
{
    internal const string DiagnosticId = "E128432";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Minimal API handler wraps the result value",
        "The handler wraps the value in {0}; return the value directly to use the typed serialization path",
        "E128-Performance",
        DiagnosticSeverity.Warning,
        true,
        "A minimal API handler that returns TypedResults.Ok(value), TypedResults.Json(value), " +
        "Results.Ok(value), or Results.Json(value) creates a result wrapper on every request. " +
        "Returning the value directly lets the endpoint choose the typed serialization path at build time.");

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
            if (!SyntaxTokenScan.ContainsAny(start.Compilation, ["TypedResults", "Results"], start.CancellationToken))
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
        if (!IsEndpointMapCall(context, invocation, types)
            || context.SemanticModel.GetOperation(invocation, context.CancellationToken) is not IInvocationOperation operation)
        {
            return;
        }

        foreach (var argument in operation.Arguments)
        {
            AnalyzeHandlerArgument(context, argument, types);
        }
    }

    private static bool IsEndpointMapCall(
        SyntaxNodeAnalysisContext context,
        InvocationExpressionSyntax invocation,
        Types types)
    {
        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method)
        {
            return false;
        }

        return (EndpointMapMethods.Contains(method.Name)
                || string.Equals(method.Name, EndpointMapMethods.MapFallbackName, StringComparison.Ordinal))
               && (MetadataTypes.Contains(types.EndpointExtensions, method.ContainingType)
                   || MetadataTypes.Contains(types.FallbackExtensions, method.ContainingType));
    }

    private static void AnalyzeHandlerArgument(
        SyntaxNodeAnalysisContext context,
        IArgumentOperation argument,
        Types types)
    {
        if (argument.Parameter is null
            || !TypeSymbols.IsNamed(argument.Parameter.Type, "Delegate", "System")
            || argument.Syntax is not ArgumentSyntax
            {
                Expression: SimpleLambdaExpressionSyntax or ParenthesizedLambdaExpressionSyntax
            } argumentSyntax)
        {
            return;
        }

        AnalyzeHandler(context, (AnonymousFunctionExpressionSyntax)argumentSyntax.Expression, types);
    }

    private static void AnalyzeHandler(
        SyntaxNodeAnalysisContext context,
        AnonymousFunctionExpressionSyntax lambda,
        Types types)
    {
        if (TryGetWrapperCall(context, lambda, types) is not { } call)
        {
            return;
        }

        var valueExpression = call.Wrapper.ArgumentList.Arguments[0].Expression;
        if (IsUnsupportedExpression(valueExpression)
            || context.SemanticModel.GetTypeInfo(valueExpression, context.CancellationToken).Type is not { } valueType
            || valueType is IErrorTypeSymbol
            || IsUnsupportedType(valueType)
            || IsMismatchedTypeArgument(call.Callee, valueType))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Rule,
            call.Wrapper.GetLocation(),
            $"{call.Callee.ContainingType.Name}.{call.Callee.Name}"));
    }

    private static (InvocationExpressionSyntax Wrapper, IMethodSymbol Callee)? TryGetWrapperCall(
        SyntaxNodeAnalysisContext context,
        AnonymousFunctionExpressionSyntax lambda,
        Types types)
    {
        if (AnonymousFunctions.HasAsyncModifier(lambda)
            || lambda is ParenthesizedLambdaExpressionSyntax { ReturnType: not null }
            || lambda.ExpressionBody is not { } body)
        {
            return null;
        }

        if (ExpressionUnwrapper.Parentheses(body) is not InvocationExpressionSyntax invocation
            || invocation.ArgumentList.Arguments.Count is not 1)
        {
            return null;
        }

        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || !IsTargetCall(method, types))
        {
            return null;
        }

        return (invocation, method);
    }

    private static bool IsTargetCall(IMethodSymbol callee, Types types)
    {
        return (MetadataTypes.Contains(types.TypedResults, callee.ContainingType)
                || MetadataTypes.Contains(types.Results, callee.ContainingType))
               && (string.Equals(callee.Name, "Ok", StringComparison.Ordinal)
                   || string.Equals(callee.Name, "Json", StringComparison.Ordinal));
    }

    private static bool IsUnsupportedExpression(ExpressionSyntax expression)
    {
        if (expression is ThrowExpressionSyntax
            or ImplicitObjectCreationExpressionSyntax
            or DefaultExpressionSyntax)
        {
            return true;
        }

        return expression is LiteralExpressionSyntax literal
               && (literal.IsKind(SyntaxKind.NullLiteralExpression)
                   || literal.IsKind(SyntaxKind.DefaultLiteralExpression));
    }

    private static bool IsUnsupportedType(ITypeSymbol valueType)
    {
        if (valueType.SpecialType is SpecialType.System_Void
                or SpecialType.System_String
                or SpecialType.System_Object)
        {
            return true;
        }

        if (valueType is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T })
        {
            return true;
        }

        return valueType.NullableAnnotation is NullableAnnotation.Annotated
               || TaskTypes.IsTaskOrValueTask(valueType);
    }

    private static bool IsMismatchedTypeArgument(IMethodSymbol callee, ITypeSymbol valueType)
    {
        return !callee.TypeArguments.IsEmpty
               && !SymbolEqualityComparer.Default.Equals(callee.TypeArguments[0], valueType);
    }

    private sealed class Types
    {
        internal Types(Compilation compilation)
        {
            EndpointExtensions = MetadataTypes.Find(
                compilation,
                "Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions");
            FallbackExtensions = MetadataTypes.Find(
                compilation,
                "Microsoft.AspNetCore.Builder.FallbackEndpointRouteBuilderExtensions");
            TypedResults = MetadataTypes.Find(compilation, "Microsoft.AspNetCore.Http.TypedResults");
            Results = MetadataTypes.Find(compilation, "Microsoft.AspNetCore.Http.Results");
        }

        internal ImmutableArray<INamedTypeSymbol> EndpointExtensions { get; }

        internal ImmutableArray<INamedTypeSymbol> FallbackExtensions { get; }

        internal ImmutableArray<INamedTypeSymbol> TypedResults { get; }

        internal ImmutableArray<INamedTypeSymbol> Results { get; }

        internal bool HasSurface =>
            (!EndpointExtensions.IsEmpty || !FallbackExtensions.IsEmpty)
            && (!TypedResults.IsEmpty || !Results.IsEmpty);
    }
}
